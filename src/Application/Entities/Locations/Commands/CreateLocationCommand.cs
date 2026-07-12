using Application.Common.Interfaces.Queries;
using Application.Common.Persistence;
using Application.Common.Interfaces.Repositories;
using Application.Entities.Locations.Exceptions;
using Domain.Models.Locations;
using LanguageExt;
using MediatR;

namespace Application.Entities.Locations.Commands
{
    public record CreateLocationCommand : IRequest<Either<LocationException, Location>>
    {
        public required string Name { get; init; }
        public required Guid LocationTypeId { get; init; }
        public required string? Address { get; init; }
        public required double Latitude { get; init; }
        public required double Longitude { get; init; }
        public required bool IsActive { get; init; } = true;
    }

    public class CreateLocationCommandHandler(
        ILocationRepository repository,
        ILocationsQueries queries,
        ILocationTypeQueries locationTypeQueries)
        : IRequestHandler<CreateLocationCommand, Either<LocationException, Location>>
    {
        public async Task<Either<LocationException, Location>> Handle(
            CreateLocationCommand request,
            CancellationToken cancellationToken)
        {
            var locationTypeId = new LocationTypeId(request.LocationTypeId);

            // Перевірка існування LocationType
            var locationType = await locationTypeQueries.GetByIdAsync(locationTypeId, cancellationToken);
            if (locationType.IsNone)
                return new LocationTypeNotFoundForLocationException(locationTypeId);

            // Перевірка на існування Location з таким іменем
            var existing = await queries.GetByTitleAsync(request.Name, cancellationToken);

            return await existing.MatchAsync(
                l => new LocationAlreadyExistsException(l.Id),
                () => CreateEntity(request, cancellationToken));
        }

        private async Task<Either<LocationException, Location>> CreateEntity(
            CreateLocationCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var locationTypeId = new LocationTypeId(request.LocationTypeId);

                var newLocation = Location.New(
                    request.Name,
                    locationTypeId,
                    request.Address,
                    request.Latitude,
                    request.Longitude,
                    request.IsActive);

                var result = await repository.AddAsync(newLocation, cancellationToken);
                return result;
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                return new LocationAlreadyExistsException(LocationId.Empty());
            }
            catch (Exception ex)
            {
                return new UnhandledLocationException(LocationId.Empty(), ex);
            }
        }
    }
}
