using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Application.Entities.VehicleModels.Exceptions;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleModels.Commands
{
    public record UpdateVehicleModelCommand : IRequest<Either<VehicleModelException, VehicleModel>>
    {
        public required Guid Id { get; init; }
        public required string Title { get; init; }
        public required Guid VehicleBrandId { get; init; }
        public required Guid VehicleCategoryId { get; init; }
    }

    public class UpdateVehicleModelCommandHandler(
        IVehicleModelQueries queries,
        IVehicleBrandQueries brandQueries,
        IVehicleCategoryQueries categoryQueries,
        IVehicleModelRepository repository)
        : IRequestHandler<UpdateVehicleModelCommand, Either<VehicleModelException, VehicleModel>>
    {
        public async Task<Either<VehicleModelException, VehicleModel>> Handle(
            UpdateVehicleModelCommand request,
            CancellationToken cancellationToken)
        {
            var brandId = new VehicleBrandId(request.VehicleBrandId);
            if ((await brandQueries.GetByIdAsync(brandId, cancellationToken)).IsNone)
                return new VehicleBrandNotFoundForModelException(brandId);

            var categoryId = new VehicleCategoryId(request.VehicleCategoryId);
            if ((await categoryQueries.GetByIdAsync(categoryId, cancellationToken)).IsNone)
                return new VehicleCategoryNotFoundForModelException(categoryId);

            var id = new VehicleModelId(request.Id);
            var entity = await queries.GetByIdAsync(id, cancellationToken);

            return await entity.MatchAsync(
                model => UpdateEntity(model, request, brandId, categoryId, cancellationToken),
                () => new VehicleModelNotFoundException(id));
        }

        private async Task<Either<VehicleModelException, VehicleModel>> UpdateEntity(
            VehicleModel entity,
            UpdateVehicleModelCommand request,
            VehicleBrandId brandId,
            VehicleCategoryId categoryId,
            CancellationToken cancellationToken)
        {
            try
            {
                entity.Update(request.Title, brandId, categoryId);
                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                return new VehicleModelAlreadyExistsException(entity.Id);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleModelException(entity.Id, ex);
            }
        }
    }
}
