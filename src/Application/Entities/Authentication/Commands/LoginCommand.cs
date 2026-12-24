using Domain.Models.Roles;
using Application.Common.Interfaces.Services;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Security;
using Application.Common.Settings;
using Application.Entities.Authentication.Exceptions;
using Domain.Models.Users;
using LanguageExt;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Entities.Authentication.Commands
{
    public record LoginCommand : IRequest<Either<AuthenticationException, AuthenticationResult>>
    {
        /// <summary>Email, телефон або ім'я користувача.</summary>
        public required string Login { get; init; }
        public required string Password { get; init; }
        public string Client { get; init; } = SessionClients.Mobile;
        public string? DeviceName { get; init; }
        /// <summary>Адреса клієнта: для лічильника спроб і журналу.</summary>
        public string? RemoteAddress { get; init; }
    }

    public record AuthenticationResult(
        User User,
        string AccessToken,
        string RefreshToken,
        string Client,
        DateTime SessionExpiresAt);

    public class LoginCommandHandler(
        IUsersQueries usersQueries,
        IRolesQueries rolesQueries,
        SessionIssuer sessionIssuer,
        ISubscriptionAccess subscription,
        AdminLoginSettings adminLogin,
        LoginAttempts attempts,
        ILogger<LoginCommandHandler> logger)
        : IRequestHandler<LoginCommand, Either<AuthenticationException, AuthenticationResult>>
    {
        private static readonly Lazy<string> UnknownUserHash =
            new(() => BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString()));

        public async Task<Either<AuthenticationException, AuthenticationResult>> Handle(
            LoginCommand request,
            CancellationToken cancellationToken)
        {
            // На сервері, де вхід паролем у панель вимкнено, відмова не залежить від пароля.
            if (request.Client == SessionClients.Admin && !adminLogin.AllowPassword)
                return new AdminPasswordLoginDisabledException();

            // Логін у журнал не пишемо: пошта й телефон — персональні дані.
            if (!attempts.TryBegin(request.Login, request.RemoteAddress))
            {
                logger.LogWarning("Вхід заблоковано: забагато спроб. Адреса {Address}, клієнт {Client}.",
                    request.RemoteAddress, request.Client);
                return new TooManyAttemptsException();
            }

            var userOption = await usersQueries.GetByLoginAsync(request.Login, cancellationToken);
            var user = userOption.MatchUnsafe(u => u, () => null);

            // Неіснуючий логін перевіряється так само довго, як і хибний пароль.
            var passwordValid = user?.VerifyPassword(request.Password)
                                ?? BCrypt.Net.BCrypt.Verify(request.Password, UnknownUserHash.Value);

            if (user is null || !passwordValid)
            {
                if (user is null)
                    logger.LogWarning("Невдалий вхід: невідомий логін. Адреса {Address}, клієнт {Client}.", request.RemoteAddress, request.Client);
                else
                    logger.LogWarning("Невдалий вхід: хибний пароль. Адреса {Address}, клієнт {Client}, користувач {UserId}.", request.RemoteAddress, request.Client, user.Id.Value);
                return new InvalidCredentialsException();
            }

            attempts.Succeeded(request.Login, request.RemoteAddress);

            if (!user.IsActive)
                return new UserNotActiveException(user.Id);

            var roleOption = await rolesQueries.GetByIdAsync(user.RoleId, cancellationToken);

            if (roleOption.IsNone)
                return new RoleNotFoundForAuthenticationException(user.RoleId);

            var roleName = roleOption.Match(r => r.Title, () => "User");

            // Адмін-панель — для власника компанії й адміністратора; розробник застосунку бачить у ній
            // лише системні налаштування (ліміт розпізнавань), даних компаній — ні.
            if (request.Client == SessionClients.Admin
                && roleName is not (RoleNames.Owner or RoleNames.Admin or RoleNames.AppDeveloper))
                return new AdminPanelForbiddenException();

            // До першої оплати панель закрита: власник компанії лише в демо на телефоні. Розробник
            // застосунку належить службовій компанії без підписки й даних компаній не бачить.
            if (request.Client == SessionClients.Admin
                && roleName != RoleNames.AppDeveloper
                && (await subscription.GetAsync(user.CompanyId, cancellationToken)).State == SubscriptionState.Demo)
                return new SubscriptionRequiredException();

            return await sessionIssuer.StartAsync(
                user, roleName, request.Client, request.DeviceName, cancellationToken);
        }
    }
}
