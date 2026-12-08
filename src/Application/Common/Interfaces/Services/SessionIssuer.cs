using Application.Common.Interfaces.Authentication;
using Application.Common.Interfaces.Repositories;
using Application.Common.Settings;
using Application.Entities.Authentication.Commands;
using Domain.Models.Users;

namespace Application.Common.Interfaces.Services
{
    /// <summary>Відкриває нову сесію пристрою після входу чи реєстрації.</summary>
    public class SessionIssuer(
        IUserSessionRepository sessions,
        IJwtTokenGenerator jwtTokenGenerator,
        SessionSettings settings)
    {
        public async Task<AuthenticationResult> StartAsync(
            User user,
            string roleName,
            string client,
            string? deviceName,
            CancellationToken cancellationToken)
        {
            var refreshToken = jwtTokenGenerator.GenerateRefreshToken();
            var session = await sessions.AddAsync(
                UserSession.New(user.Id, client, deviceName, SessionTokens.Hash(refreshToken),
                    client == SessionClients.Admin
                        ? TimeSpan.FromHours(settings.AdminHours)
                        : TimeSpan.FromDays(settings.MobileDays)),
                cancellationToken);

            return new AuthenticationResult(
                user,
                jwtTokenGenerator.GenerateAccessToken(user, roleName, session.Id),
                refreshToken,
                session.Client,
                session.ExpiresAt);
        }
    }
}
