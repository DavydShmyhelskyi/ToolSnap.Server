using Application.Common;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Application.Entities.VehicleCategories.Exceptions;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleCategories.Commands
{
    public record CreateVehicleCategoryCommand : IRequest<Either<VehicleCategoryException, VehicleCategory>>
    {
        public required string Title { get; init; }
        public required VehicleUsageUnit UsageUnit { get; init; }
    }

    public class CreateVehicleCategoryCommandHandler(
        IVehicleCategoryQueries queries,
        IVehicleCategoryRepository repository,
        ICurrentUser currentUser,
        ICurrentTenant currentTenant)
        : IRequestHandler<CreateVehicleCategoryCommand, Either<VehicleCategoryException, VehicleCategory>>
    {
        public async Task<Either<VehicleCategoryException, VehicleCategory>> Handle(
            CreateVehicleCategoryCommand request,
            CancellationToken cancellationToken)
        {
            var existing = await queries.GetByTitleAsync(request.Title, cancellationToken);

            return await existing.MatchAsync(
                entity => new VehicleCategoryAlreadyExistsException(entity.Id),
                () => CreateEntity(request, cancellationToken));
        }

        private async Task<Either<VehicleCategoryException, VehicleCategory>> CreateEntity(
            CreateVehicleCategoryCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var entity = VehicleCategory.New(request.Title, request.UsageUnit);
                entity.CompanyId = currentUser.DictionaryOwner(currentTenant);
                return await repository.AddAsync(entity, cancellationToken);
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                return new VehicleCategoryAlreadyExistsException(VehicleCategoryId.Empty());
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleCategoryException(VehicleCategoryId.Empty(), ex);
            }
        }
    }
}
