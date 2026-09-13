using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Application.Entities.VehicleCategories.Exceptions;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleCategories.Commands
{
    public record DeleteVehicleCategoryCommand : IRequest<Either<VehicleCategoryException, VehicleCategory>>
    {
        public required Guid Id { get; init; }
    }

    public class DeleteVehicleCategoryCommandHandler(
        IVehicleCategoryQueries queries,
        IVehicleCategoryRepository repository)
        : IRequestHandler<DeleteVehicleCategoryCommand, Either<VehicleCategoryException, VehicleCategory>>
    {
        public async Task<Either<VehicleCategoryException, VehicleCategory>> Handle(
            DeleteVehicleCategoryCommand request,
            CancellationToken cancellationToken)
        {
            var id = new VehicleCategoryId(request.Id);
            var entity = await queries.GetByIdAsync(id, cancellationToken);

            return await entity.MatchAsync(
                found => DeleteEntity(found, cancellationToken),
                () => new VehicleCategoryNotFoundException(id));
        }

        private async Task<Either<VehicleCategoryException, VehicleCategory>> DeleteEntity(
            VehicleCategory entity,
            CancellationToken cancellationToken)
        {
            try
            {
                return await repository.DeleteAsync(entity, cancellationToken);
            }
            catch (Exception ex) when (ForeignKeyViolation.Is(ex))
            {
                // Довідник використовується - видаляти не можна.
                return new VehicleCategoryInUseException(entity.Id);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleCategoryException(entity.Id, ex);
            }
        }
    }
}
