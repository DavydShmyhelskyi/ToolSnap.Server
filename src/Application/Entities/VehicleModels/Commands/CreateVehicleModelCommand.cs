using Application.Common;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Application.Entities.VehicleModels.Exceptions;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleModels.Commands
{
    public record CreateVehicleModelCommand : IRequest<Either<VehicleModelException, VehicleModel>>
    {
        public required string Title { get; init; }
        public required Guid VehicleBrandId { get; init; }
        public required Guid VehicleCategoryId { get; init; }
    }

    public class CreateVehicleModelCommandHandler(
        IVehicleModelQueries queries,
        IVehicleBrandQueries brandQueries,
        IVehicleCategoryQueries categoryQueries,
        IVehicleModelRepository repository,
        ICurrentUser currentUser,
        ICurrentTenant currentTenant)
        : IRequestHandler<CreateVehicleModelCommand, Either<VehicleModelException, VehicleModel>>
    {
        public async Task<Either<VehicleModelException, VehicleModel>> Handle(
            CreateVehicleModelCommand request,
            CancellationToken cancellationToken)
        {
            var brandId = new VehicleBrandId(request.VehicleBrandId);
            var brand = await brandQueries.GetByIdAsync(brandId, cancellationToken);
            if (brand.IsNone)
                return new VehicleBrandNotFoundForModelException(brandId);

            var categoryId = new VehicleCategoryId(request.VehicleCategoryId);
            var category = await categoryQueries.GetByIdAsync(categoryId, cancellationToken);
            if (category.IsNone)
                return new VehicleCategoryNotFoundForModelException(categoryId);

            // Ключ моделі - (бренд, категорія, назва): "Sprinter" від Mercedes
            // у категорії "бус" і в категорії "фургон" - різні моделі.
            var existing = await queries.GetByKeyAsync(brandId, categoryId, request.Title, cancellationToken);

            return await existing.MatchAsync(
                model => new VehicleModelAlreadyExistsException(model.Id),
                () => CreateEntity(request, brandId, categoryId, cancellationToken));
        }

        private async Task<Either<VehicleModelException, VehicleModel>> CreateEntity(
            CreateVehicleModelCommand request,
            VehicleBrandId brandId,
            VehicleCategoryId categoryId,
            CancellationToken cancellationToken)
        {
            try
            {
                var model = VehicleModel.New(request.Title, brandId, categoryId);
                model.CompanyId = currentUser.DictionaryOwner(currentTenant);
                return await repository.AddAsync(model, cancellationToken);
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                return new VehicleModelAlreadyExistsException(VehicleModelId.Empty());
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleModelException(VehicleModelId.Empty(), ex);
            }
        }
    }
}
