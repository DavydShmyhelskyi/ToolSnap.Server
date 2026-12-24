using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common;
using Application.Common.Persistence;
using Domain.Models.Sync;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Entities.Sync.Commands;

/// <summary>
/// Невідправлені дії з вимкненого пристрою. Не виконуються: адміністратор їх лише
/// бачить. Доказ особи — токен оновлення тієї самої, вже закритої сесії.
/// </summary>
public record RecordSyncReviewCommand : IRequest<bool>
{
    public required string RefreshToken { get; init; }
    public required IReadOnlyList<PhoneAction> Actions { get; init; }
}

public class RecordSyncReviewCommandHandler(
    IUserSessionRepository sessions,
    IUsersQueries usersQueries,
    ISyncActionRepository actions,
    IStoredFileRepository fileRepository,
    IFileStorage fileStorage,
    ITenantControl tenant,
    SyncActionExecutor executor,
    IApplicationDbContext dbContext,
    ILogger<RecordSyncReviewCommandHandler> logger)
    : IRequestHandler<RecordSyncReviewCommand, bool>
{
    /// <summary>Стільки ж, скільки діє позначка часу дії в синхронізації.</summary>
    private static readonly TimeSpan AcceptedAfterClosing = TimeSpan.FromDays(62);

    /// <summary>Більше від одного працівника на перегляд не приймаємо: справжня черга значно менша.</summary>
    private const int MaxPerUser = 1000;

    public async Task<bool> Handle(RecordSyncReviewCommand request, CancellationToken cancellationToken)
    {
        var session = await sessions.FindByTokenHashAsync(
            SessionTokens.Hash(request.RefreshToken), cancellationToken);
        if (session is null)
            return false;

        var user = await usersQueries.GetForSessionAsync(session.UserId, cancellationToken);
        if (user is null)
            return false;

        // Жива сесія надсилає дії звичайним шляхом, а давно закрита вже нічого не винна.
        var now = DateTime.UtcNow;
        if (session.IsActive(now) && user.IsActive || session.RevokedAt < now - AcceptedAfterClosing)
            return false;

        tenant.UseCompany(user.CompanyId);

        var stored = await actions.CountReviewAsync(user.Id, cancellationToken);
        foreach (var action in request.Actions.Take(Math.Max(MaxPerUser - stored, 0)))
        {
            if (await actions.FindAsync(action.Id, cancellationToken) is not null)
                continue;

            // Файл, його рядок і дія — разом: інакше лишився б рядок без файла.
            using var transaction = await dbContext.BeginTransactionAsync(cancellationToken);
            await using var uploads = fileStorage.Track();
            try
            {
                await StoreAsync(action, user, stored++ < SyncFiles.MaxPerUser, cancellationToken);
                transaction.Commit();
                uploads.Keep();
            }
            catch (Exception ex) when (UniqueViolation.Is(ex) || InvalidValueViolation.Is(ex))
            {
                // Зіпсована дія чи той самий запит двічі водночас: решту все одно записуємо. Будь-який інший збій іде
                // далі: телефон після успішної відповіді стирає чергу, і дії зникли б без сліду.
                transaction.Rollback();
                dbContext.ClearTracked();
                logger.LogWarning(ex, "Дію {ActionId} з вимкненого пристрою не записано.", action.Id);
            }
        }

        return true;
    }

    private async Task StoreAsync(PhoneAction action, Domain.Models.Users.User user, bool withFile,
        CancellationToken cancellationToken)
    {
        var record = SyncAction.New(action.Id, user.Id, action.Type, action.OccurredAt.ToUniversalTime(),
            SyncStatuses.Review, "Пристрій вимкнено до відправлення.",
            await executor.DescribeAsync(action, cancellationToken));
        record.CompanyId = user.CompanyId;
        if (withFile)
            await SyncFiles.AttachAsync(record, action, fileRepository, fileStorage, cancellationToken);
        await actions.AddAsync(record, cancellationToken);
    }
}
