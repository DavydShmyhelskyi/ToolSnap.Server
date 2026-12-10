using Domain.Models.Roles;
using Application.Common.Interfaces.Services;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Settings;
using Application.Entities.Authentication.Exceptions;
using Domain.Models.Users;
using LanguageExt;
using MediatR;

namespace Application.Entities.Authentication.Commands
{
    public record LoginCommand : IRequest<Either<AuthenticationException, AuthenticationResult>>
    {
        /// <summary>Email, телефон або ім'я користувача.</summary>
        public required string Login { get; init; }
        public required string Password { get; init; }
        public string Client { get; init; } = SessionClients.Mobile;
        public string? DeviceName { get; init; }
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
        AdminLoginSettings adminLogin)
        : IRequestHandler<LoginCommand, Either<AuthenticationException, AuthenticationResult>>
    {
        public async Task<Either<AuthenticationException, AuthenticationResult>> Handle(
            LoginCommand request,
            CancellationToken cancellationToken)
        {
            var userOption = await usersQueries.GetByLoginAsync(request.Login, cancellationToken);

            if (userOption.IsNone)
                return new InvalidCredentialsException();

            var user = userOption.Match(u => u, () => throw new InvalidOperationException());

            if (!user.VerifyPassword(request.Password))
                return new InvalidCredentialsException();

            if (!user.IsActive)
                return new UserNotActiveException(user.Id);

            var roleOption = await rolesQueries.GetByIdAsync(user.RoleId, cancellationToken);

            if (roleOption.IsNone)
                return new RoleNotFoundForAuthenticationException(user.RoleId);

            var roleName = roleOption.Match(r => r.Title, () => "User");

            // На хостингу в панель входять за кодом із застосунку, а не паролем.
            if (request.Client == SessionClients.Admin && !adminLogin.AllowPassword)
                return new AdminPasswordLoginDisabledException();

            // Адмін-панель — для замовника й адміністратора; розробник застосунку бачить у ній
            // лише системні налаштування (ліміт розпізнавань), даних компаній — ні.
            if (request.Client == SessionClients.Admin
                && roleName is not (RoleNames.Owner or RoleNames.Admin or RoleNames.AppDeveloper))
                return new AdminPanelForbiddenException();

            // До першої оплати панель закрита: замовник лише в демо на телефоні. Розробник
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
