using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Application.Entities.VehicleBrands.Exceptions;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleBrands.Commands
{
    public record UpdateVehicleBrandCommand : IRequest<Either<VehicleBrandException, VehicleBrand>>
    {
        public required Guid Id { get; init; }
        public required string Title { get; init; }
    }

    public class UpdateVehicleBrandCommandHandler(
        IVehicleBrandQueries queries,
        IVehicleBrandRepository repository)
        : IRequestHandler<UpdateVehicleBrandCommand, Either<VehicleBrandException, VehicleBrand>>
    {
        public async Task<Either<VehicleBrandException, VehicleBrand>> Handle(
            UpdateVehicleBrandCommand request,
            CancellationToken cancellationToken)
        {
            var id = new VehicleBrandId(request.Id);
            var entity = await queries.GetByIdAsync(id, cancellationToken);

            return await entity.MatchAsync(
                found => UpdateEntity(found, request, cancellationToken),
                () => new VehicleBrandNotFoundException(id));
        }

        private async Task<Either<VehicleBrandException, VehicleBrand>> UpdateEntity(
            VehicleBrand entity,
            UpdateVehicleBrandCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                entity.Update(request.Title);
                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                return new VehicleBrandAlreadyExistsException(entity.Id);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleBrandException(entity.Id, ex);
            }
        }
    }
}
