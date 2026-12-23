using Application.Common.Behaviours;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.VehicleCouplings.Exceptions;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleCouplings.Commands
{
    public record UncoupleVehiclesCommand : ICompanyOperation, IRequest<Either<VehicleCouplingException, VehicleCoupling>>
    {
        public required Guid Id { get; init; }
    }

    public class UncoupleVehiclesCommandHandler(
        IVehicleOperationQueries operationQueries,
        IVehicleCouplingRepository repository)
        : IRequestHandler<UncoupleVehiclesCommand, Either<VehicleCouplingException, VehicleCoupling>>
    {
        public async Task<Either<VehicleCouplingException, VehicleCoupling>> Handle(
            UncoupleVehiclesCommand request,
            CancellationToken cancellationToken)
        {
            var id = new VehicleCouplingId(request.Id);
            var coupling = await operationQueries.GetCouplingByIdAsync(id, cancellationToken);

            return await coupling.MatchAsync(
                entity => Uncouple(entity, cancellationToken),
                () => new VehicleCouplingNotFoundException(id));
        }

        private async Task<Either<VehicleCouplingException, VehicleCoupling>> Uncouple(
            VehicleCoupling entity,
            CancellationToken cancellationToken)
        {
            if (entity.UncoupledAt is not null)
                return new VehicleCouplingAlreadyClosedException(entity.Id);

            try
            {
                entity.Uncouple();
                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleCouplingException(entity.Id, ex);
            }
        }
    }
}
