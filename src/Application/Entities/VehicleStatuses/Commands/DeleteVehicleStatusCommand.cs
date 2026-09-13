using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Application.Entities.VehicleStatuses.Exceptions;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleStatuses.Commands
{
    public record DeleteVehicleStatusCommand : IRequest<Either<VehicleStatusException, VehicleStatus>>
    {
        public required Guid Id { get; init; }
    }

    public class DeleteVehicleStatusCommandHandler(
        IVehicleStatusQueries queries,
        IVehicleStatusRepository repository)
        : IRequestHandler<DeleteVehicleStatusCommand, Either<VehicleStatusException, VehicleStatus>>
    {
        public async Task<Either<VehicleStatusException, VehicleStatus>> Handle(
            DeleteVehicleStatusCommand request,
            CancellationToken cancellationToken)
        {
            var id = new VehicleStatusId(request.Id);
            var entity = await queries.GetByIdAsync(id, cancellationToken);

            return await entity.MatchAsync(
                found => DeleteEntity(found, cancellationToken),
                () => new VehicleStatusNotFoundException(id));
        }

        private async Task<Either<VehicleStatusException, VehicleStatus>> DeleteEntity(
            VehicleStatus entity,
            CancellationToken cancellationToken)
        {
            try
            {
                return await repository.DeleteAsync(entity, cancellationToken);
            }
            catch (Exception ex) when (ForeignKeyViolation.Is(ex))
            {
                // Довідник використовується - видаляти не можна.
                return new VehicleStatusInUseException(entity.Id);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleStatusException(entity.Id, ex);
            }
        }
    }
}
