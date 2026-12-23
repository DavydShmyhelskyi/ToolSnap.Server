using Application.Common;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Domain.Models.Users;
using Application.Entities.Authentication.Exceptions;
using LanguageExt;
using MediatR;

namespace Application.Entities.Authentication.Commands
{
    public record RevokeTokenCommand : IRequest<Either<AuthenticationException, LanguageExt.Unit>>
    {
        public required string RefreshToken { get; init; }
    }

    public class RevokeTokenCommandHandler(IUserSessionRepository sessions, IUserDevicesRepository devices)
        : IRequestHandler<RevokeTokenCommand, Either<AuthenticationException, LanguageExt.Unit>>
    {
        public async Task<Either<AuthenticationException, LanguageExt.Unit>> Handle(
            RevokeTokenCommand request,
            CancellationToken cancellationToken)
        {
            var session = await sessions.FindByTokenHashAsync(
                SessionTokens.Hash(request.RefreshToken), cancellationToken);

            if (session is null)
                return new InvalidRefreshTokenException();

            // Той самий телефон міг саме оновлювати токен: тоді закриваємо вже оновлену сесію.
            UserSession? current = session;
            for (var attempt = 0; attempt < 5 && current is not null; attempt++)
            {
                current.Revoke(DateTime.UtcNow);
                if (await sessions.TrySaveAsync(cancellationToken)) break;
                current = await sessions.FindAsync(session.Id, session.UserId, cancellationToken);
            }
            // Після виходу на цей телефон більше нічого не йде.
            await devices.RemoveForSessionAsync(session.Id, cancellationToken);

            return LanguageExt.Unit.Default;
        }
    }
}
