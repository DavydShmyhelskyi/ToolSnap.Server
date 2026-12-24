using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Application.Entities.Users.Exceptions;
using Domain.Models.Users;
using LanguageExt;
using MediatR;

namespace Application.Entities.Users.Commands
{
    public record DeleteUserCommand : IRequest<Either<UserException, User>>
    {
        public required Guid UserId { get; init; }
    }

    public class DeleteUserCommandHandler(
        IUsersQueries queries,
        IUsersRepository repository,
        IRolesQueries rolesQueries,
        ICurrentUser currentUser,
        IStoredFileRepository fileRepository,
        IFileStorage fileStorage)
        : IRequestHandler<DeleteUserCommand, Either<UserException, User>>
    {
        public async Task<Either<UserException, User>> Handle(
            DeleteUserCommand request,
            CancellationToken cancellationToken)
        {
            var id = new UserId(request.UserId);
            var entity = await queries.GetByIdAsync(id, cancellationToken);

            return await entity.MatchAsync(
                u => DeleteUser(u, cancellationToken),
                () => new UserNotFoundException());
        }

        private async Task<Either<UserException, User>> DeleteUser(
            User entity,
            CancellationToken cancellationToken)
        {
            if (currentUser.IsSelf(entity)
                || !await currentUser.CanManageAsync(entity, rolesQueries, cancellationToken))
                return new UserActionForbiddenException("Ви не можете видалити цього користувача.");

            try
            {
                var photo = entity.Photo;
                var deleted = await repository.DeleteAsync(entity, cancellationToken);
                if (photo is not null)
                {
                    await fileStorage.DeleteAsync(photo.StorageKey, cancellationToken);
                    await fileRepository.DeleteAsync(photo, cancellationToken);
                }

                return deleted;
            }
            catch (Exception ex) when (ForeignKeyViolation.Is(ex))
            {
                return new UserInUseException(entity.Id);
            }
            catch (Exception ex)
            {
                return new UnhandledUserException(entity.Id, ex);
            }
        }
    }
}