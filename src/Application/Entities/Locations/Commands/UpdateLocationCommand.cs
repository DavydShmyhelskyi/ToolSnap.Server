using Application.Common.Interfaces;
using Application.Common.Persistence;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.Locations.Exceptions;
using Domain.Models.Locations;
using LanguageExt;
using MediatR;
using System.Net;
using Unit = LanguageExt.Unit;


namespace Application.Entities.Locations.Commands
{
    public record UpdateLocationCommand : IRequest<Either<LocationException, Location>>
    {
        public required Guid LocationId { get; init; }
        public required string Name { get; init; }
        public required Guid LocationTypeId { get; init; }
        public string? Address { get; init; }
        public required double Latitude { get; init; }
        public required double Longitude { get; init; }
        public bool? IsActive { get; init; }
    }

    public class UpdateLocationCommandHandler(
        ILocationsQueries queries,
        ILocationRepository repository,
        ILocationTypeQueries locationTypeQueries)
        : IRequestHandler<UpdateLocationCommand, Either<LocationException, Location>>
    {
        public async Task<Either<LocationException, Location>> Handle(
            UpdateLocationCommand request,
            CancellationToken cancellationToken)
        {
            var id = new LocationId(request.LocationId);
            var entity = await queries.GetByIdAsync(id, cancellationToken);

            return await entity.MatchAsync(
                l => UpdateEntity(l, request, cancellationToken),
                () => new LocationNotFoundException(id));
        }


        private async Task<Either<LocationException, Location>> UpdateEntity(
            Location entity,
            UpdateLocationCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var locationTypeId = new LocationTypeId(request.LocationTypeId);
                // Власний тип іншої компанії в базі є, тому зовнішній ключ його не відхилить.
                if ((await locationTypeQueries.GetByIdAsync(locationTypeId, cancellationToken)).IsNone)
                    return new LocationTypeNotFoundForLocationException(locationTypeId);

                entity.Update(request.Name, locationTypeId, request.Address, request.Latitude, request.Longitude);

                if (request.IsActive == true)
                    entity.Activate();
                else if (request.IsActive == false)
                    entity.Deactivate();

                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                return new LocationAlreadyExistsException(entity.Id);
            }
            catch (Exception ex)
            {
                return new UnhandledLocationException(entity.Id, ex);
            }

        }

    }
}
