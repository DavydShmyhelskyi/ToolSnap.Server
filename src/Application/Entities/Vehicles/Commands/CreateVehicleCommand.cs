using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Application.Common.Persistence;
using Application.Entities.Vehicles.Exceptions;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.Vehicles.Commands
{
    public record CreateVehicleCommand : IRequest<Either<VehicleException, Vehicle>>
    {
        // Клієнт присилає категорію (обовязково), бренд і модель - опційно.
        // Усе це зводиться до однієї моделі: власних category_id/brand_id у
        // техніки немає.
        public required Guid VehicleCategoryId { get; init; }
        public Guid? VehicleBrandId { get; init; }
        public Guid? VehicleModelId { get; init; }
        public required Guid VehicleStatusId { get; init; }
        public string? PlateNumber { get; init; }
        public string? Vin { get; init; }
        public int? YearMade { get; init; }
        public decimal Price { get; init; }
    }

    public class CreateVehicleCommandHandler(
        IVehicleRepository repository,
        IVehicleModelResolver modelResolver,
        IVehicleStatusQueries statusQueries)
        : IRequestHandler<CreateVehicleCommand, Either<VehicleException, Vehicle>>
    {
        public async Task<Either<VehicleException, Vehicle>> Handle(
            CreateVehicleCommand request,
            CancellationToken cancellationToken)
        {
            var statusId = new VehicleStatusId(request.VehicleStatusId);
            if ((await statusQueries.GetByIdAsync(statusId, cancellationToken)).IsNone)
                return new VehicleStatusNotFoundException(statusId);

            var resolved = await modelResolver.ResolveAsync(
                new VehicleCategoryId(request.VehicleCategoryId),
                request.VehicleBrandId.HasValue ? new VehicleBrandId(request.VehicleBrandId.Value) : null,
                request.VehicleModelId.HasValue ? new VehicleModelId(request.VehicleModelId.Value) : null,
                cancellationToken);

            return await resolved.MatchAsync(
                model => CreateEntity(model, request, statusId, cancellationToken),
                error => Task.FromResult<Either<VehicleException, Vehicle>>(error.ToVehicleException()));
        }

        private async Task<Either<VehicleException, Vehicle>> CreateEntity(
            VehicleModel model,
            CreateVehicleCommand request,
            VehicleStatusId statusId,
            CancellationToken cancellationToken)
        {
            try
            {
                var vehicle = Vehicle.New(
                    model.Id,
                    statusId,
                    request.PlateNumber,
                    request.Vin,
                    request.YearMade,
                    request.Price);

                return await repository.AddAsync(vehicle, cancellationToken);
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                return new VehicleAlreadyExistsException(VehicleId.Empty());
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleException(VehicleId.Empty(), ex);
            }
        }
    }
}
