using Application.Common.Behaviours;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.VehicleCouplings.Exceptions;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleCouplings.Commands
{
    /// <summary>
    /// Зчепити тягач із причепом/агрегатом. Обидві одиниці лишаються
    /// самостійними: у кожної свій статус, локація й закріплення.
    /// </summary>
    public record CoupleVehiclesCommand : ICompanyOperation, IRequest<Either<VehicleCouplingException, VehicleCoupling>>
    {
        public required Guid TractorVehicleId { get; init; }
        public required Guid TrailerVehicleId { get; init; }
    }

    public class CoupleVehiclesCommandHandler(
        IVehicleQueries vehicleQueries,
        IVehicleOperationQueries operationQueries,
        IVehicleCouplingRepository repository)
        : IRequestHandler<CoupleVehiclesCommand, Either<VehicleCouplingException, VehicleCoupling>>
    {
        public async Task<Either<VehicleCouplingException, VehicleCoupling>> Handle(
            CoupleVehiclesCommand request,
            CancellationToken cancellationToken)
        {
            var tractorId = new VehicleId(request.TractorVehicleId);
            var trailerId = new VehicleId(request.TrailerVehicleId);

            if (tractorId == trailerId)
                return new SelfCouplingException(tractorId);

            if ((await vehicleQueries.GetByIdAsync(tractorId, cancellationToken)).IsNone)
                return new VehicleNotFoundForCouplingException(tractorId);

            if ((await vehicleQueries.GetByIdAsync(trailerId, cancellationToken)).IsNone)
                return new VehicleNotFoundForCouplingException(trailerId);

            if ((await operationQueries.GetActiveCouplingAsync(tractorId, cancellationToken)).IsSome)
                return new VehicleAlreadyCoupledException(tractorId);

            if ((await operationQueries.GetActiveCouplingAsync(trailerId, cancellationToken)).IsSome)
                return new VehicleAlreadyCoupledException(trailerId);

            try
            {
                var coupling = VehicleCoupling.New(tractorId, trailerId);
                return await repository.AddAsync(coupling, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleCouplingException(VehicleCouplingId.Empty(), ex);
            }
        }
    }
}
