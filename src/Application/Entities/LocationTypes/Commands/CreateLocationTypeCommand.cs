using Application.Common;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Persistence;
using Application.Common.Interfaces.Repositories;
using Application.Entities.LocationTypes.Exceptions;
using Domain.Models.Locations;
using LanguageExt;
using MediatR;

namespace Application.Entities.LocationTypes.Commands
{
    public record CreateLocationTypeCommand : IRequest<Either<LocationTypeException, LocationType>>
    {
        public required string Title { get; init; }
    }

    public class CreateLocationTypeCommandHandler(
        ILocationTypeQueries queries,
        ILocationTypeRepository repository,
        ICurrentUser currentUser,
        ICurrentTenant currentTenant)
        : IRequestHandler<CreateLocationTypeCommand, Either<LocationTypeException, LocationType>>
    {
        public async Task<Either<LocationTypeException, LocationType>> Handle(
            CreateLocationTypeCommand request,
            CancellationToken cancellationToken)
        {
            var existing = await queries.GetByTitleAsync(request.Title, cancellationToken);

            return await existing.MatchAsync(
                lt => new LocationTypeAlreadyExistsException(lt.Id),
                () => CreateEntity(request, cancellationToken));
        }

        private async Task<Either<LocationTypeException, LocationType>> CreateEntity(
            CreateLocationTypeCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var newLocationType = LocationType.New(request.Title);
                newLocationType.CompanyId = currentUser.DictionaryOwner(currentTenant);
                var result = await repository.AddAsync(newLocationType, cancellationToken);
                return result;
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                return new LocationTypeAlreadyExistsException(LocationTypeId.Empty());
            }
            catch (Exception ex)
            {
                return new UnhandledLocationTypeException(LocationTypeId.Empty(), ex);
            }
        }
    }
}