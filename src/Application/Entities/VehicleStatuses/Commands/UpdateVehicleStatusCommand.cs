using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Application.Entities.VehicleStatuses.Exceptions;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleStatuses.Commands
{
    public record UpdateVehicleStatusCommand : IRequest<Either<VehicleStatusException, VehicleStatus>>
    {
        public required Guid Id { get; init; }
        public required string Title { get; init; }
    }

    public class UpdateVehicleStatusCommandHandler(
        IVehicleStatusQueries queries,
        IVehicleStatusRepository repository)
        : IRequestHandler<UpdateVehicleStatusCommand, Either<VehicleStatusException, VehicleStatus>>
    {
        public async Task<Either<VehicleStatusException, VehicleStatus>> Handle(
            UpdateVehicleStatusCommand request,
            CancellationToken cancellationToken)
        {
            var id = new VehicleStatusId(request.Id);
            var entity = await queries.GetByIdAsync(id, cancellationToken);

            return await entity.MatchAsync(
                found => UpdateEntity(found, request, cancellationToken),
                () => new VehicleStatusNotFoundException(id));
        }

        private async Task<Either<VehicleStatusException, VehicleStatus>> UpdateEntity(
            VehicleStatus entity,
            UpdateVehicleStatusCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                entity.Update(request.Title);
                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                return new VehicleStatusAlreadyExistsException(entity.Id);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleStatusException(entity.Id, ex);
            }
        }
    }
}
