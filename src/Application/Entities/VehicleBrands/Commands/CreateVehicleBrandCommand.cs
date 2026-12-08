using Application.Common;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Application.Entities.VehicleBrands.Exceptions;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleBrands.Commands
{
    public record CreateVehicleBrandCommand : IRequest<Either<VehicleBrandException, VehicleBrand>>
    {
        public required string Title { get; init; }
    }

    public class CreateVehicleBrandCommandHandler(
        IVehicleBrandQueries queries,
        IVehicleBrandRepository repository,
        ICurrentUser currentUser,
        ICurrentTenant currentTenant)
        : IRequestHandler<CreateVehicleBrandCommand, Either<VehicleBrandException, VehicleBrand>>
    {
        public async Task<Either<VehicleBrandException, VehicleBrand>> Handle(
            CreateVehicleBrandCommand request,
            CancellationToken cancellationToken)
        {
            var existing = await queries.GetByTitleAsync(request.Title, cancellationToken);

            return await existing.MatchAsync(
                entity => new VehicleBrandAlreadyExistsException(entity.Id),
                () => CreateEntity(request, cancellationToken));
        }

        private async Task<Either<VehicleBrandException, VehicleBrand>> CreateEntity(
            CreateVehicleBrandCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var entity = VehicleBrand.New(request.Title);
                entity.CompanyId = currentUser.DictionaryOwner(currentTenant);
                return await repository.AddAsync(entity, cancellationToken);
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                return new VehicleBrandAlreadyExistsException(VehicleBrandId.Empty());
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleBrandException(VehicleBrandId.Empty(), ex);
            }
        }
    }
}
