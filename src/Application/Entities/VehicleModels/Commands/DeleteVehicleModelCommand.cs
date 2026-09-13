using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Application.Entities.VehicleModels.Exceptions;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleModels.Commands
{
    public record DeleteVehicleModelCommand : IRequest<Either<VehicleModelException, VehicleModel>>
    {
        public required Guid Id { get; init; }
    }

    public class DeleteVehicleModelCommandHandler(
        IVehicleModelQueries queries,
        IVehicleModelRepository repository)
        : IRequestHandler<DeleteVehicleModelCommand, Either<VehicleModelException, VehicleModel>>
    {
        public async Task<Either<VehicleModelException, VehicleModel>> Handle(
            DeleteVehicleModelCommand request,
            CancellationToken cancellationToken)
        {
            var id = new VehicleModelId(request.Id);
            var entity = await queries.GetByIdAsync(id, cancellationToken);

            return await entity.MatchAsync(
                model => DeleteEntity(model, cancellationToken),
                () => new VehicleModelNotFoundException(id));
        }

        private async Task<Either<VehicleModelException, VehicleModel>> DeleteEntity(
            VehicleModel entity,
            CancellationToken cancellationToken)
        {
            try
            {
                return await repository.DeleteAsync(entity, cancellationToken);
            }
            catch (Exception ex) when (ForeignKeyViolation.Is(ex))
            {
                return new VehicleModelInUseException(entity.Id);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleModelException(entity.Id, ex);
            }
        }
    }
}
