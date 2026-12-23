using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.Users.Exceptions;
using Domain.Models.Users;
using FluentValidation;
using LanguageExt;
using MediatR;

namespace Application.Entities.Users.Commands
{
    /// <summary>Вимкнути один пристрій: свій або працівника, яким можна керувати.</summary>
    public record RevokeUserSessionCommand : IRequest<Either<UserException, LanguageExt.Unit>>
    {
        public required Guid UserId { get; init; }
        public required Guid SessionId { get; init; }
    }

    public class RevokeUserSessionCommandHandler(
        IUsersQueries queries,
        IRolesQueries rolesQueries,
        IUserSessionRepository sessions,
        IUserDevicesRepository devices,
        ICurrentUser currentUser)
        : IRequestHandler<RevokeUserSessionCommand, Either<UserException, LanguageExt.Unit>>
    {
        public async Task<Either<UserException, LanguageExt.Unit>> Handle(
            RevokeUserSessionCommand request,
            CancellationToken cancellationToken)
        {
            var user = await queries.GetByIdAsync(new UserId(request.UserId), cancellationToken);

            return await user.MatchAsync(
                found => RevokeAsync(found, new UserSessionId(request.SessionId), cancellationToken),
                () => new UserNotFoundException());
        }

        private async Task<Either<UserException, LanguageExt.Unit>> RevokeAsync(
            User user,
            UserSessionId sessionId,
            CancellationToken cancellationToken)
        {
            if (!currentUser.IsSelf(user)
                && !await currentUser.CanManageAsync(user, rolesQueries, cancellationToken))
                return new UserActionForbiddenException("Ви не можете змінювати цього користувача.");

            var session = await sessions.FindAsync(sessionId, user.Id, cancellationToken);
            if (session is null)
                return new UserSessionNotFoundException();

            // Телефон міг саме оновлювати токен: тоді вимикаємо вже оновлену сесію.
            UserSession? current = session;
            for (var attempt = 0; attempt < 5 && current is not null; attempt++)
            {
                current.Disable(DateTime.UtcNow);
                if (await sessions.TrySaveAsync(cancellationToken)) break;
                current = await sessions.FindAsync(sessionId, user.Id, cancellationToken);
            }
            await devices.RemoveForSessionAsync(session.Id, cancellationToken);
            return LanguageExt.Unit.Default;
        }
    }

    public class RevokeUserSessionCommandValidator : AbstractValidator<RevokeUserSessionCommand>
    {
        public RevokeUserSessionCommandValidator()
        {
            RuleFor(x => x.UserId).NotEmpty();
            RuleFor(x => x.SessionId).NotEmpty();
        }
    }
}
