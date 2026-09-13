using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Application.Entities.Vehicles.Exceptions;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.Vehicles.Commands
{
    public record DeleteVehicleCommand : IRequest<Either<VehicleException, Vehicle>>
    {
        public required Guid Id { get; init; }
    }

    public class DeleteVehicleCommandHandler(
        IVehicleQueries queries,
        IVehicleRepository repository)
        : IRequestHandler<DeleteVehicleCommand, Either<VehicleException, Vehicle>>
    {
        public async Task<Either<VehicleException, Vehicle>> Handle(
            DeleteVehicleCommand request,
            CancellationToken cancellationToken)
        {
            var id = new VehicleId(request.Id);
            var vehicle = await queries.GetByIdAsync(id, cancellationToken);

            return await vehicle.MatchAsync(
                entity => DeleteEntity(entity, cancellationToken),
                () => new VehicleNotFoundException(id));
        }

        private async Task<Either<VehicleException, Vehicle>> DeleteEntity(
            Vehicle entity,
            CancellationToken cancellationToken)
        {
            try
            {
                return await repository.DeleteAsync(entity, cancellationToken);
            }
            catch (Exception ex) when (ForeignKeyViolation.Is(ex))
            {
                // Є закріплення, ТО, документи чи заправки - краще перевести
                // в статус «списана», ніж видаляти.
                return new VehicleInUseException(entity.Id);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleException(entity.Id, ex);
            }
        }
    }
}
