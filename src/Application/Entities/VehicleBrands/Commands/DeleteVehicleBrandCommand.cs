using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Application.Entities.VehicleBrands.Exceptions;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleBrands.Commands
{
    public record DeleteVehicleBrandCommand : IRequest<Either<VehicleBrandException, VehicleBrand>>
    {
        public required Guid Id { get; init; }
    }

    public class DeleteVehicleBrandCommandHandler(
        IVehicleBrandQueries queries,
        IVehicleBrandRepository repository)
        : IRequestHandler<DeleteVehicleBrandCommand, Either<VehicleBrandException, VehicleBrand>>
    {
        public async Task<Either<VehicleBrandException, VehicleBrand>> Handle(
            DeleteVehicleBrandCommand request,
            CancellationToken cancellationToken)
        {
            var id = new VehicleBrandId(request.Id);
            var entity = await queries.GetByIdAsync(id, cancellationToken);

            return await entity.MatchAsync(
                found => DeleteEntity(found, cancellationToken),
                () => new VehicleBrandNotFoundException(id));
        }

        private async Task<Either<VehicleBrandException, VehicleBrand>> DeleteEntity(
            VehicleBrand entity,
            CancellationToken cancellationToken)
        {
            try
            {
                return await repository.DeleteAsync(entity, cancellationToken);
            }
            catch (Exception ex) when (ForeignKeyViolation.Is(ex))
            {
                // Довідник використовується - видаляти не можна.
                return new VehicleBrandInUseException(entity.Id);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleBrandException(entity.Id, ex);
            }
        }
    }
}
