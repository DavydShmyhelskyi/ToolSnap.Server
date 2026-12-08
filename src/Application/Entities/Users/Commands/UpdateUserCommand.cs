using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.Users.Exceptions;
using Domain.Models.Roles;
using Domain.Models.Users;
using LanguageExt;
using MediatR;

namespace Application.Entities.Users.Commands
{
    public record UpdateUserCommand : IRequest<Either<UserException, User>>
    {
        public required Guid UserId { get; init; }
        public required string FullName { get; init; }
        public required string Email { get; init; }
        /// <summary><c>null</c> — залишити поточну роль.</summary>
        public Guid? RoleId { get; init; }
    }

    public class UpdateUserCommandHandler(
        IUsersQueries queries,
        IUsersRepository repository,
        IRolesQueries rolesQueries,
        ICurrentUser currentUser)
        : IRequestHandler<UpdateUserCommand, Either<UserException, User>>
    {
        public async Task<Either<UserException, User>> Handle(
            UpdateUserCommand request,
            CancellationToken cancellationToken)
        {
            var id = new UserId(request.UserId);
            var entity = await queries.GetByIdAsync(id, cancellationToken);

            return await entity.MatchAsync(
                u => UpdateEntity(u, request, cancellationToken),
                () => new UserNotFoundException());
        }

        private async Task<Either<UserException, User>> UpdateEntity(
            User entity,
            UpdateUserCommand request,
            CancellationToken cancellationToken)
        {
            var roleId = request.RoleId.HasValue ? new RoleId(request.RoleId.Value) : entity.RoleId;

            if (!currentUser.IsSelf(entity)
                && !await currentUser.CanManageAsync(entity, rolesQueries, cancellationToken))
                return new UserActionForbiddenException("Ви не можете змінювати цього користувача.");

            if (roleId != entity.RoleId)
            {
                if (currentUser.IsSelf(entity))
                    return new UserActionForbiddenException("Власну роль змінити не можна.");

                var role = await rolesQueries.GetByIdAsync(roleId, cancellationToken);
                if (role.IsNone)
                    return new RoleNotFoundForUserException(roleId);

                if (!role.Match(r => RoleNames.CanAssign(currentUser.Role, r.Title), () => false))
                    return new UserActionForbiddenException("Ви не можете призначити цю роль.");
            }

            try
            {
                entity.Update(request.FullName, request.Email, roleId);
                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledUserException(entity.Id, ex);
            }
        }
    }
}