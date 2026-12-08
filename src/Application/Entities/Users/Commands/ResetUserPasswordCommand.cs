using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.Users.Exceptions;
using Domain.Models.Users;
using LanguageExt;
using MediatR;

namespace Application.Entities.Users.Commands
{
    /// <summary>Новий тимчасовий пароль замість забутого; усі пристрої працівника виходять.</summary>
    public record ResetUserPasswordCommand : IRequest<Either<UserException, string>>
    {
        public required Guid UserId { get; init; }
    }

    public class ResetUserPasswordCommandHandler(
        IUsersQueries queries,
        IUsersRepository repository,
        IUserSessionRepository sessions,
        IRolesQueries rolesQueries,
        ICurrentUser currentUser)
        : IRequestHandler<ResetUserPasswordCommand, Either<UserException, string>>
    {
        public async Task<Either<UserException, string>> Handle(
            ResetUserPasswordCommand request,
            CancellationToken cancellationToken)
        {
            var found = await queries.GetByIdAsync(new UserId(request.UserId), cancellationToken);

            return await found.MatchAsync(
                user => Reset(user, cancellationToken),
                () => new UserNotFoundException());
        }

        private async Task<Either<UserException, string>> Reset(User user, CancellationToken cancellationToken)
        {
            // Власний пароль змінюють, а не скидають.
            if (currentUser.IsSelf(user)
                || !await currentUser.CanManageAsync(user, rolesQueries, cancellationToken))
                return new UserActionForbiddenException("Ви не можете скинути пароль цього користувача.");

            try
            {
                var password = Logins.TemporaryPassword();
                user.SetTemporaryPassword(password);
                await repository.UpdateAsync(user, cancellationToken);
                await sessions.RevokeAllAsync(user.Id, null, cancellationToken);
                return password;
            }
            catch (Exception ex)
            {
                return new UnhandledUserException(user.Id, ex);
            }
        }
    }
}
