using Application.Common.Behaviours;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.Vehicles.Exceptions;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.Vehicles.Commands
{
    public record ChangeVehicleStatusCommand : ICompanyOperation, IRequest<Either<VehicleException, Vehicle>>
    {
        public required Guid Id { get; init; }
        public required Guid VehicleStatusId { get; init; }
    }

    public class ChangeVehicleStatusCommandHandler(
        IVehicleQueries queries,
        IVehicleStatusQueries statusQueries,
        IVehicleRepository repository)
        : IRequestHandler<ChangeVehicleStatusCommand, Either<VehicleException, Vehicle>>
    {
        public async Task<Either<VehicleException, Vehicle>> Handle(
            ChangeVehicleStatusCommand request,
            CancellationToken cancellationToken)
        {
            var statusId = new VehicleStatusId(request.VehicleStatusId);
            if ((await statusQueries.GetByIdAsync(statusId, cancellationToken)).IsNone)
                return new VehicleStatusNotFoundException(statusId);

            var id = new VehicleId(request.Id);
            var vehicle = await queries.GetByIdAsync(id, cancellationToken);

            return await vehicle.MatchAsync(
                entity => ChangeStatus(entity, statusId, cancellationToken),
                () => new VehicleNotFoundException(id));
        }

        private async Task<Either<VehicleException, Vehicle>> ChangeStatus(
            Vehicle entity,
            VehicleStatusId statusId,
            CancellationToken cancellationToken)
        {
            try
            {
                entity.ChangeStatus(statusId);
                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleException(entity.Id, ex);
            }
        }
    }
}
