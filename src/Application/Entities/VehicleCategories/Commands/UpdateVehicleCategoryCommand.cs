using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Application.Entities.VehicleCategories.Exceptions;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleCategories.Commands
{
    public record UpdateVehicleCategoryCommand : IRequest<Either<VehicleCategoryException, VehicleCategory>>
    {
        public required Guid Id { get; init; }
        public required string Title { get; init; }
        public required VehicleUsageUnit UsageUnit { get; init; }
    }

    public class UpdateVehicleCategoryCommandHandler(
        IVehicleCategoryQueries queries,
        IVehicleCategoryRepository repository)
        : IRequestHandler<UpdateVehicleCategoryCommand, Either<VehicleCategoryException, VehicleCategory>>
    {
        public async Task<Either<VehicleCategoryException, VehicleCategory>> Handle(
            UpdateVehicleCategoryCommand request,
            CancellationToken cancellationToken)
        {
            var id = new VehicleCategoryId(request.Id);
            var entity = await queries.GetByIdAsync(id, cancellationToken);

            return await entity.MatchAsync(
                found => UpdateEntity(found, request, cancellationToken),
                () => new VehicleCategoryNotFoundException(id));
        }

        private async Task<Either<VehicleCategoryException, VehicleCategory>> UpdateEntity(
            VehicleCategory entity,
            UpdateVehicleCategoryCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                entity.Update(request.Title, request.UsageUnit);
                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                return new VehicleCategoryAlreadyExistsException(entity.Id);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleCategoryException(entity.Id, ex);
            }
        }
    }
}
