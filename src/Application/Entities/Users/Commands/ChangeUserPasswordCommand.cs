using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Security;
using Application.Entities.Users.Exceptions;
using Domain.Models.Users;
using LanguageExt;
using MediatR;

namespace Application.Entities.Users.Commands
{
    public record ChangeUserPasswordCommand : IRequest<Either<UserException, User>>
    {
        public required Guid UserId { get; init; }
        public required string CurrentPassword { get; init; }
        public required string NewPassword { get; init; }
    }

    public class ChangeUserPasswordCommandHandler(
        IUsersQueries queries,
        IUsersRepository repository,
        IUserSessionRepository sessions,
        ICurrentUser currentUser,
        LoginAttempts attempts)
        : IRequestHandler<ChangeUserPasswordCommand, Either<UserException, User>>
    {
        public async Task<Either<UserException, User>> Handle(
            ChangeUserPasswordCommand request,
            CancellationToken cancellationToken)
        {
            var userId = new UserId(request.UserId);
            var entity = await queries.GetByIdAsync(userId, cancellationToken);

            return await entity.MatchAsync(
                u => VerifyAndChange(u, request, cancellationToken),
                () => new UserNotFoundException());
        }

        private async Task<Either<UserException, User>> VerifyAndChange(
            User user,
            ChangeUserPasswordCommand request,
            CancellationToken cancellationToken)
        {
            // Той самий захист від перебору, що й на вході, але з власним рахунком.
            var key = $"password@{user.Id.Value}";
            if (!attempts.TryBegin(key, null))
                return new TooManyPasswordAttemptsException(user.Id);
            if (!user.VerifyPassword(request.CurrentPassword))
                return new InvalidUserPasswordException(user.Id);
            attempts.Succeeded(key, null);

            try
            {
                user.ChangePassword(request.NewPassword);
                var updated = await repository.UpdateAsync(user, cancellationToken);
                // Решта пристроїв виходить; той, з якого змінили пароль, лишається.
                await sessions.RevokeAllAsync(user.Id, currentUser.SessionId, cancellationToken);
                return updated;
            }
            catch (Exception ex)
            {
                return new UnhandledUserException(user.Id, ex);
            }
        }
    }
}