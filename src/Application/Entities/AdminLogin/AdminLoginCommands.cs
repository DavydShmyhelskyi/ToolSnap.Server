using System.Security.Cryptography;
using Application.Common;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Application.Entities.Authentication.Commands;
using Domain.Models.Roles;
using Domain.Models.Users;
using LanguageExt;
using MediatR;

namespace Application.Entities.AdminLogin;

public abstract class AdminLoginException(string message) : Exception(message);

public class AdminLoginPendingException() : AdminLoginException("Очікуємо підтвердження в застосунку.");
public class AdminLoginExpiredException() : AdminLoginException("Код прострочено. Запросіть новий.");
public class AdminLoginDeniedException() : AdminLoginException("Вхід відхилено в застосунку.");
public class AdminLoginNotFoundException() : AdminLoginException("Такого коду немає або він уже не діє.");
public class AdminLoginForbiddenException(string message) : AdminLoginException(message);
public class AdminLoginSubscriptionException()
    : AdminLoginException("Панель відкривається після оплати підписки.");

/// <param name="Code">Показується браузеру один раз; у базі лише його геш.</param>
public record AdminLoginStarted(Guid Id, string Code, string Secret, DateTime ExpiresAt);

public record AdminLoginInfo(Guid Id, string Browser, DateTime RequestedAt, DateTime ExpiresAt);

/// <summary>Панель просить код. Кому саме відкриють вхід, вирішить той, хто підтвердить.</summary>
public record StartAdminLoginCommand : IRequest<AdminLoginStarted>
{
    public string Browser { get; init; } = "Невідомий браузер";
}

public class StartAdminLoginCommandHandler(IAdminLoginRepository requests)
    : IRequestHandler<StartAdminLoginCommand, AdminLoginStarted>
{
    public async Task<AdminLoginStarted> Handle(StartAdminLoginCommand command, CancellationToken cancellationToken)
    {
        await requests.PurgeOldAsync(DateTime.UtcNow.AddDays(-1), cancellationToken);

        var secret = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        // Код має бути унікальним серед тих, що ще чекають: інакше підтвердили б не той запит.
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
            var request = AdminLoginRequest.New(SessionTokens.Hash(code), SessionTokens.Hash(secret), command.Browser);
            if (await requests.AddAsync(request, cancellationToken))
                return new AdminLoginStarted(request.Id, code, secret, request.ExpiresAt);
        }

        throw new InvalidOperationException("Не вдалося створити код входу.");
    }
}

/// <summary>Застосунок знайшов запит за кодом, щоб показати, звідки його надіслано.</summary>
public record FindAdminLoginCommand : IRequest<Either<AdminLoginException, AdminLoginInfo>>
{
    public required string Code { get; init; }
}

public class FindAdminLoginCommandHandler(
    IAdminLoginRepository requests,
    ICurrentTenant tenant,
    ISubscriptionAccess subscription)
    : IRequestHandler<FindAdminLoginCommand, Either<AdminLoginException, AdminLoginInfo>>
{
    public async Task<Either<AdminLoginException, AdminLoginInfo>> Handle(
        FindAdminLoginCommand command, CancellationToken cancellationToken)
    {
        // До першої оплати панель закрита, тож і код вводити немає навіщо.
        if ((await subscription.GetAsync(tenant.CompanyId, cancellationToken)).State == SubscriptionState.Demo)
            return new AdminLoginSubscriptionException();

        var now = DateTime.UtcNow;
        var request = await requests.FindPendingByCodeAsync(
            SessionTokens.Hash(command.Code.Trim()), now, cancellationToken);
        if (request is null || request.IsExpired(now))
            return new AdminLoginNotFoundException();

        return new AdminLoginInfo(request.Id, request.Browser, request.RequestedAt, request.ExpiresAt);
    }
}

/// <summary>Власник чи адміністратор підтверджує або відхиляє вхід.</summary>
public record ReviewAdminLoginCommand : IRequest<Either<AdminLoginException, LanguageExt.Unit>>
{
    public required Guid RequestId { get; init; }
    public required bool Approve { get; init; }
}

public class ReviewAdminLoginCommandHandler(
    IAdminLoginRepository requests,
    ICurrentUser currentUser,
    ICurrentTenant tenant,
    ISubscriptionAccess subscription)
    : IRequestHandler<ReviewAdminLoginCommand, Either<AdminLoginException, LanguageExt.Unit>>
{
    public async Task<Either<AdminLoginException, LanguageExt.Unit>> Handle(
        ReviewAdminLoginCommand command, CancellationToken cancellationToken)
    {
        if (currentUser.Id is not { } userId
            || currentUser.Role is not (RoleNames.Owner or RoleNames.Admin or RoleNames.AppDeveloper))
            return new AdminLoginForbiddenException("Підтверджувати вхід може лише власник компанії чи адміністратор.");

        var now = DateTime.UtcNow;
        var request = await requests.FindAsync(command.RequestId, cancellationToken);
        if (request is null || request.Status != AdminLoginStatuses.Pending || request.IsExpired(now))
            return new AdminLoginNotFoundException();

        if (command.Approve
            && (await subscription.GetAsync(tenant.CompanyId, cancellationToken)).State == SubscriptionState.Demo)
            return new AdminLoginSubscriptionException();

        if (command.Approve) request.Approve(userId, now);
        else request.Deny(userId, now);

        await requests.SaveAsync(cancellationToken);
        return LanguageExt.Unit.Default;
    }
}

/// <summary>Браузер забирає результат: за секретом, що знає лише він.</summary>
public record CompleteAdminLoginCommand : IRequest<Either<AdminLoginException, AuthenticationResult>>
{
    public required Guid RequestId { get; init; }
    public required string Secret { get; init; }
    public string? DeviceName { get; init; }
}

public class CompleteAdminLoginCommandHandler(
    IAdminLoginRepository requests,
    IUsersQueries users,
    IRolesQueries roles,
    ISubscriptionAccess subscription,
    SessionIssuer sessions)
    : IRequestHandler<CompleteAdminLoginCommand, Either<AdminLoginException, AuthenticationResult>>
{
    public async Task<Either<AdminLoginException, AuthenticationResult>> Handle(
        CompleteAdminLoginCommand command, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var request = await requests.FindAsync(command.RequestId, cancellationToken);
        if (request is null)
            return new AdminLoginNotFoundException();

        if (!request.CheckSecret(SessionTokens.Hash(command.Secret)))
        {
            await requests.SaveAsync(cancellationToken);
            return new AdminLoginNotFoundException();
        }

        if (request.IsExpired(now) && request.Status == AdminLoginStatuses.Pending)
            return new AdminLoginExpiredException();

        switch (request.Status)
        {
            case AdminLoginStatuses.Pending:
                return new AdminLoginPendingException();
            case AdminLoginStatuses.Denied:
                return new AdminLoginDeniedException();
            case AdminLoginStatuses.Consumed:
                return new AdminLoginNotFoundException();
        }

        // Схвалення діє, поки не минув строк запиту; видати токен можна один раз.
        if (request.IsExpired(now) || request.ApprovedBy is not { } userId)
            return new AdminLoginExpiredException();

        var user = await users.GetForSessionAsync(userId, cancellationToken);
        if (user is null || !user.IsActive)
            return new AdminLoginDeniedException();

        var role = (await roles.GetByIdAsync(user.RoleId, cancellationToken)).MatchUnsafe(r => r.Title, () => null);
        if (role is not (RoleNames.Owner or RoleNames.Admin or RoleNames.AppDeveloper))
            return new AdminLoginForbiddenException("Панель лише для власника компанії, адміністратора й розробника застосунку.");

        // Розробник застосунку — службова компанія без підписки (див. SubscriptionFilter).
        if (role != RoleNames.AppDeveloper
            && (await subscription.GetAsync(user.CompanyId, cancellationToken)).State == SubscriptionState.Demo)
            return new AdminLoginSubscriptionException();

        if (!await requests.TryConsumeAsync(request.Id, cancellationToken))
            return new AdminLoginNotFoundException();

        return await sessions.StartAsync(user, role, SessionClients.Admin, command.DeviceName ?? request.Browser,
            cancellationToken);
    }
}
