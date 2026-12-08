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
    public record UpdateVehicleCommand : IRequest<Either<VehicleException, Vehicle>>
    {
        public required Guid Id { get; init; }
        public Guid? VehicleCategoryId { get; init; }
        public Guid? VehicleBrandId { get; init; }
        public Guid? VehicleModelId { get; init; }
        public string? PlateNumber { get; init; }
        public string? Vin { get; init; }
        public int? YearMade { get; init; }
        /// <summary><c>null</c> — залишити поточну ціну.</summary>
        public decimal? Price { get; init; }
    }

    public class UpdateVehicleCommandHandler(
        IVehicleQueries queries,
        IVehicleRepository repository,
        IVehicleModelResolver modelResolver)
        : IRequestHandler<UpdateVehicleCommand, Either<VehicleException, Vehicle>>
    {
        public async Task<Either<VehicleException, Vehicle>> Handle(
            UpdateVehicleCommand request,
            CancellationToken cancellationToken)
        {
            var id = new VehicleId(request.Id);
            var vehicle = await queries.GetByIdAsync(id, cancellationToken);
            if (vehicle.IsNone)
                return new VehicleNotFoundException(id);

            var entity = vehicle.Match(v => v, () => throw new InvalidOperationException());

            // Категорія живе на моделі: якщо клієнт її не прислав, беремо поточну.
            var categoryId = request.VehicleCategoryId.HasValue
                ? new VehicleCategoryId(request.VehicleCategoryId.Value)
                : entity.Model?.VehicleCategoryId;

            if (categoryId is null)
                return new VehicleCategoryNotFoundException(new VehicleCategoryId(Guid.Empty));

            var resolved = await modelResolver.ResolveAsync(
                categoryId,
                request.VehicleBrandId.HasValue ? new VehicleBrandId(request.VehicleBrandId.Value) : null,
                request.VehicleModelId.HasValue ? new VehicleModelId(request.VehicleModelId.Value) : null,
                cancellationToken);

            return await resolved.MatchAsync(
                model => UpdateEntity(entity, model, request, cancellationToken),
                error => Task.FromResult<Either<VehicleException, Vehicle>>(error.ToVehicleException()));
        }

        private async Task<Either<VehicleException, Vehicle>> UpdateEntity(
            Vehicle entity,
            VehicleModel model,
            UpdateVehicleCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                entity.Update(model.Id, request.PlateNumber, request.Vin, request.YearMade, request.Price ?? entity.Price);
                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                return new VehicleAlreadyExistsException(entity.Id);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleException(entity.Id, ex);
            }
        }
    }
}
