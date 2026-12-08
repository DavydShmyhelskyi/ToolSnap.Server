using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Application.Entities.Roles.Exceptions;
using Domain.Models.Roles;
using LanguageExt;
using MediatR;

namespace Application.Entities.Roles.Commands
{
    public record DeleteRoleCommand : IRequest<Either<RoleException, Role>>
    {
        public required Guid RoleId { get; init; }
    }

    public class DeleteRoleCommandHandler(
        IRolesQueries queries,
        IRolesRepository repository)
        : IRequestHandler<DeleteRoleCommand, Either<RoleException, Role>>
    {
        public async Task<Either<RoleException, Role>> Handle(
            DeleteRoleCommand request,
            CancellationToken cancellationToken)
        {
            var id = new RoleId(request.RoleId);
            var entity = await queries.GetByIdAsync(id, cancellationToken);

            return await entity.MatchAsync(
                r => DeleteEntity(r, cancellationToken),
                () => new RoleNotFoundException(id));
        }

        private async Task<Either<RoleException, Role>> DeleteEntity(
            Role entity,
            CancellationToken cancellationToken)
        {
            if (RoleNames.System.Contains(entity.Title))
                return new SystemRoleProtectedException(entity.Id);

            try
            {
                return await repository.DeleteAsync(entity, cancellationToken);
            }
            catch (Exception ex) when (ForeignKeyViolation.Is(ex))
            {
                return new RoleInUseException(entity.Id);
            }
            catch (Exception ex)
            {
                return new UnhandledRoleException(entity.Id, ex);
            }
        }
    }
}