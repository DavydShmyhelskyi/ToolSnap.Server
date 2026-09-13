using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Application.Entities.VehicleStatuses.Exceptions;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleStatuses.Commands
{
    public record CreateVehicleStatusCommand : IRequest<Either<VehicleStatusException, VehicleStatus>>
    {
        public required string Title { get; init; }
    }

    public class CreateVehicleStatusCommandHandler(
        IVehicleStatusQueries queries,
        IVehicleStatusRepository repository)
        : IRequestHandler<CreateVehicleStatusCommand, Either<VehicleStatusException, VehicleStatus>>
    {
        public async Task<Either<VehicleStatusException, VehicleStatus>> Handle(
            CreateVehicleStatusCommand request,
            CancellationToken cancellationToken)
        {
            var existing = await queries.GetByTitleAsync(request.Title, cancellationToken);

            return await existing.MatchAsync(
                entity => new VehicleStatusAlreadyExistsException(entity.Id),
                () => CreateEntity(request, cancellationToken));
        }

        private async Task<Either<VehicleStatusException, VehicleStatus>> CreateEntity(
            CreateVehicleStatusCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var entity = VehicleStatus.New(request.Title);
                return await repository.AddAsync(entity, cancellationToken);
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                return new VehicleStatusAlreadyExistsException(VehicleStatusId.Empty());
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleStatusException(VehicleStatusId.Empty(), ex);
            }
        }
    }
}
