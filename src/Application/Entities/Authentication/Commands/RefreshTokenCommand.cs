using Application.Common;
using Application.Common.Interfaces.Repositories;
using Domain.Models.Users;
using Application.Common.Interfaces.Authentication;
using Application.Common.Interfaces.Queries;
using Application.Common.Settings;
using Application.Entities.Authentication.Exceptions;
using LanguageExt;
using MediatR;

namespace Application.Entities.Authentication.Commands
{
    public record RefreshTokenCommand : IRequest<Either<AuthenticationException, AuthenticationResult>>
    {
        public required string RefreshToken { get; init; }
    }

    public class RefreshTokenCommandHandler(
        IUsersQueries usersQueries,
        IUserSessionRepository sessions,
        IRolesQueries rolesQueries,
        IJwtTokenGenerator jwtTokenGenerator,
        SessionSettings settings)
        : IRequestHandler<RefreshTokenCommand, Either<AuthenticationException, AuthenticationResult>>
    {
        public async Task<Either<AuthenticationException, AuthenticationResult>> Handle(
            RefreshTokenCommand request,
            CancellationToken cancellationToken)
        {
            var presented = SessionTokens.Hash(request.RefreshToken);
            var grace = TimeSpan.FromSeconds(settings.RotationGraceSeconds);

            // Друга спроба — лише якщо ту саму сесію тим часом оновив інший запит.
            for (var attempt = 0; attempt < 3; attempt++)
            {
                var now = DateTime.UtcNow;
                var session = await sessions.FindByTokenHashAsync(presented, cancellationToken);

                if (session is null)
                    return new InvalidRefreshTokenException();

                if (!session.Accepts(presented, now, grace))
                {
                    // Токен уже замінено, а його пред'явили знову: одна з двох копій у чужих руках, і невідомо яка.
                    session.Revoke(now);
                    await sessions.TrySaveAsync(cancellationToken);
                    return new InvalidRefreshTokenException();
                }

                var user = await usersQueries.GetForSessionAsync(session.UserId, cancellationToken);

                if (user is null)
                    return new InvalidRefreshTokenException();

                // Вимкненого працівника чи пристрій телефон відрізняє від
                // простроченої сесії: лише тоді він стирає свої дані.
                if (!user.IsActive)
                    return new UserNotActiveException(user.Id);

                if (session.Disabled)
                    return new SessionDisabledException();

                if (!session.IsActive(now))
                    return new RefreshTokenExpiredException();

                var roleOption = await rolesQueries.GetByIdAsync(user.RoleId, cancellationToken);

                if (roleOption.IsNone)
                    return new RoleNotFoundForAuthenticationException(user.RoleId);

                var roleName = roleOption.Match(r => r.Title, () => "User");

                var refreshToken = jwtTokenGenerator.GenerateRefreshToken();
                session.Rotate(
                    SessionTokens.Hash(refreshToken),
                    now,
                    session.Client == SessionClients.Mobile ? TimeSpan.FromDays(settings.MobileDays) : null);

                if (await sessions.TrySaveAsync(cancellationToken))
                    return new AuthenticationResult(
                        user,
                        jwtTokenGenerator.GenerateAccessToken(user, roleName, session.Id),
                        refreshToken,
                        session.Client,
                        session.ExpiresAt);
            }

            return new InvalidRefreshTokenException();
        }
    }
}
