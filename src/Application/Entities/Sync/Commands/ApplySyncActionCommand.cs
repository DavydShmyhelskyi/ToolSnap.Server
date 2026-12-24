using Application.Common.Localization;
using Application.Common.Behaviours;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Application.Common.Settings;
using Application.Common.Persistence;
using Domain.Models.Modules;
using Domain.Models.Roles;
using Domain.Models.Sync;
using Domain.Models.Users;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Entities.Sync.Commands;

/// <summary>Одна дія з черги телефона. Виконується від імені того, хто її надіслав.</summary>
public record ApplySyncActionCommand : IRequest<SyncActionResult>
{
    public required PhoneAction Action { get; init; }
}

public class ApplySyncActionCommandHandler(
    ISyncActionRepository actions,
    IStoredFileRepository fileRepository,
    IFileStorage fileStorage,
    IApplicationDbContext dbContext,
    ICurrentUser currentUser,
    SyncActionExecutor executor,
    ISubscriptionAccess subscription,
    IModuleAccess modules,
    ICurrentTenant tenant,
    SubscriptionSettings subscriptionSettings,
    ILogger<ApplySyncActionCommandHandler> logger)
    : IRequestHandler<ApplySyncActionCommand, SyncActionResult>
{
    /// <summary>Старіші за це дати телефона вважаємо помилкою годинника.</summary>
    private static readonly TimeSpan MaxAge = TimeSpan.FromDays(62);

    public async Task<SyncActionResult> Handle(
        ApplySyncActionCommand request,
        CancellationToken cancellationToken)
    {
        var action = request.Action;
        var userId = currentUser.Id!;

        var known = await actions.FindAsync(action.Id, cancellationToken);
        if (known is not null)
            return Stored(known, userId);

        var now = DateTime.UtcNow;
        var occurredAt = action.OccurredAt.ToUniversalTime();
        if (occurredAt > now || occurredAt < now - MaxAge)
            occurredAt = now;

        if (action.Data.ViaQr && !await modules.IsEnabledAsync(tenant.CompanyId, ModuleNames.ToolQr, cancellationToken))
            action = action with { Data = action.Data.WithoutQr() };

        SyncOutcome outcome;
        SyncAction? dependency = null;
        var blocked = await BlockedBySubscriptionAsync(action, occurredAt, now, cancellationToken)
                      ?? await BlockedByModuleAsync(action, cancellationToken)
                      ?? BlockedByRole(action);
        if (action.DependsOn is { } dependsOn)
        {
            dependency = await actions.FindAsync(dependsOn, cancellationToken);
            // Попередню ще не оброблено — ця зачекає разом із нею.
            if (dependency is null || dependency.UserId != userId)
                return new SyncActionResult(action.Id, SyncStatuses.Retry);
        }

        if (blocked is not null)
        {
            outcome = SyncOutcome.Rejected(blocked);
        }
        else if (dependency is not null && dependency.Status != SyncStatuses.Applied)
        {
            outcome = SyncOutcome.Rejected("Не пройшла попередня дія, від якої залежить ця.");
        }
        else
        {
            // Прочитане для попередньої дії пакета могло застаріти.
            dbContext.ClearTracked();
            using var transaction = await dbContext.BeginTransactionAsync(cancellationToken);
            await using var uploads = fileStorage.Track();
            try
            {
                await dbContext.LockAsync(CompanyLock.Name(tenant.CompanyId), cancellationToken);
                outcome = await executor.ExecuteAsync(
                    action, occurredAt, userId, dependency?.ResultId, cancellationToken);

                if (outcome.Status == SyncStatuses.Applied)
                {
                    await actions.AddAsync(
                        SyncAction.New(action.Id, userId, action.Type, occurredAt, SyncStatuses.Applied,
                            resultId: outcome.ResultId),
                        cancellationToken);
                    transaction.Commit();
                    uploads.Keep();
                    return new SyncActionResult(action.Id, SyncStatuses.Applied);
                }

                transaction.Rollback();
            }
            catch (ValidationException ex)
            {
                transaction.Rollback();
                // Типові тексти валідатора англійські й без коду: працівникові потрібен зрозумілий, а подробиці — у журналі.
                logger.LogInformation("Дію {ActionId} типу {Type} не прийнято: {Fields}", action.Id, action.Type,
                    string.Join(", ", ex.Errors.Select(e => $"{e.PropertyName} {e.ErrorCode}")));
                outcome = SyncOutcome.Rejected(ex.Errors.Select(e => e.ErrorMessage)
                    .FirstOrDefault(m => ErrorCodes.OfMessage(m) is not null) ?? "Некоректні дані.");
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                // Той самий запит прийшов двічі водночас: переміг перший.
                transaction.Rollback();
                outcome = SyncOutcome.Retry();
            }
            catch (Exception ex) when (InvalidValueViolation.Is(ex))
            {
                transaction.Rollback();
                outcome = SyncOutcome.Rejected(SyncActionExecutor.InvalidValue);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                transaction.Rollback();
                logger.LogError(ex, "Дію {ActionId} типу {Type} не вдалося виконати", action.Id, action.Type);
                outcome = SyncOutcome.Retry();
            }
        }

        // Відкочені об'єкти не повинні потрапити в наступний SaveChanges.
        dbContext.ClearTracked();

        known = await actions.FindAsync(action.Id, cancellationToken);
        if (known is not null)
            return Stored(known, userId);

        if (outcome.Status == SyncStatuses.Retry)
            return new SyncActionResult(action.Id, SyncStatuses.Retry);

        try
        {
            await RecordAsync(action, occurredAt, userId, outcome.Error, cancellationToken);
        }
        catch (Exception ex) when (UniqueViolation.Is(ex))
        {
            // Та сама дія прийшла двічі водночас, і відмову вже записано з першого запиту.
            dbContext.ClearTracked();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Запис для адміністратора не вдався (зіпсована назва файлу чи тип): відмова однієї дії
            // все одно не має зупиняти решту пакета.
            dbContext.ClearTracked();
            logger.LogError(ex, "Відмову дії {ActionId} не записано.", action.Id);
        }

        return new SyncActionResult(
            action.Id, SyncStatuses.Rejected, outcome.Error, outcome.HolderName, outcome.HolderSince, outcome.Code);
    }

    /// <summary>
    /// Після обмеження доступу лишаються повернення, відхилення й скасування передач,
    /// заправки та квитанції. Те, що зроблено до обмеження, але дійшло пізніше, приймається.
    /// </summary>
    private async Task<string?> BlockedBySubscriptionAsync(
        PhoneAction action, DateTime occurredAt, DateTime now, CancellationToken cancellationToken)
    {
        var status = await subscription.GetAsync(tenant.CompanyId, cancellationToken);
        switch (status.State)
        {
            case SubscriptionState.Active or SubscriptionState.Grace:
                return null;
            case SubscriptionState.Restricted when Allowed.Contains(action.Type)
                                                   || status.AcceptsLateAction(subscriptionSettings, occurredAt, now):
                return null;
            case SubscriptionState.Demo:
                return "Дані компанії доступні після оплати підписки.";
            default:
                return "Підписка закінчилась: нові видачі й передачі недоступні. Оплатіть, щоб продовжити.";
        }
    }

    /// <summary>Дія додаткового модуля, який компанія вимкнула, не виконується.</summary>
    private async Task<string?> BlockedByModuleAsync(PhoneAction action, CancellationToken cancellationToken)
    {
        if (SyncActionTypes.ModuleOf(action.Type) is not { } module)
            return null;

        return await modules.IsEnabledAsync(tenant.CompanyId, module, cancellationToken)
            ? null
            : "Цей модуль у компанії вимкнено.";
    }

    /// <summary>
    /// Оренда — це розрахунки компанії з клієнтом: видає й приймає лише адміністрація, як і в панелі
    /// (політика CompanyAdmin). Старі версії застосунку показували ці дії кожному працівникові.
    /// </summary>
    private string? BlockedByRole(PhoneAction action) =>
        action.Type is SyncActionTypes.RentalHandover or SyncActionTypes.RentalReturn
        && currentUser.Role is not (RoleNames.Owner or RoleNames.Admin)
            ? "Видавати інструмент клієнту й приймати його може лише власник компанії чи адміністратор."
            : null;

    private static readonly HashSet<string> Allowed =
    [
        SyncActionTypes.ToolReturn, SyncActionTypes.VehicleReturn,
        SyncActionTypes.TransferReject, SyncActionTypes.TransferCancel,
        SyncActionTypes.VehicleTransferReject, SyncActionTypes.VehicleTransferCancel,
        SyncActionTypes.FuelAdd, SyncActionTypes.LiabilityClaim,
        // Закрити відкрите можна й після обмеження.
        SyncActionTypes.ShiftEnd, SyncActionTypes.BreakEnd, SyncActionTypes.RentalReturn
    ];

    private async Task RecordAsync(
        PhoneAction action,
        DateTime occurredAt,
        UserId userId,
        string? error,
        CancellationToken cancellationToken)
    {
        // Файл, його рядок і відмова — разом.
        using var transaction = await dbContext.BeginTransactionAsync(cancellationToken);
        await using var uploads = fileStorage.Track();
        var record = SyncAction.New(action.Id, userId, action.Type, occurredAt, SyncStatuses.Rejected,
            error, await executor.DescribeAsync(action, cancellationToken));
        // Далі відмова записується вже без фото: слід лишається, а диск не заповнити.
        if (await actions.CountWithFilesAsync(userId, cancellationToken) < SyncFiles.MaxPerUser)
            await SyncFiles.AttachAsync(record, action, fileRepository, fileStorage, cancellationToken);
        await actions.AddAsync(record, cancellationToken);
        transaction.Commit();
        uploads.Keep();
    }

    private static SyncActionResult Stored(SyncAction known, UserId userId) =>
        known.UserId == userId
            ? new SyncActionResult(known.Id,
                known.Status == SyncStatuses.Review ? SyncStatuses.Rejected : known.Status, known.Error)
            : new SyncActionResult(known.Id, SyncStatuses.Rejected, "Дію з таким ключем уже надіслано.");
}
