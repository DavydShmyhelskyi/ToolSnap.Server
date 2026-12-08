using Application.Common;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Application.Entities.VehicleDocumentTypes.Exceptions;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleDocumentTypes.Commands
{
    public record CreateVehicleDocumentTypeCommand : IRequest<Either<VehicleDocumentTypeException, VehicleDocumentType>>
    {
        public required string Title { get; init; }
    }

    public class CreateVehicleDocumentTypeCommandHandler(
        IVehicleDocumentTypeQueries queries,
        IVehicleDocumentTypeRepository repository,
        ICurrentUser currentUser,
        ICurrentTenant currentTenant)
        : IRequestHandler<CreateVehicleDocumentTypeCommand, Either<VehicleDocumentTypeException, VehicleDocumentType>>
    {
        public async Task<Either<VehicleDocumentTypeException, VehicleDocumentType>> Handle(
            CreateVehicleDocumentTypeCommand request,
            CancellationToken cancellationToken)
        {
            var existing = await queries.GetByTitleAsync(request.Title, cancellationToken);

            return await existing.MatchAsync(
                entity => new VehicleDocumentTypeAlreadyExistsException(entity.Id),
                () => CreateEntity(request, cancellationToken));
        }

        private async Task<Either<VehicleDocumentTypeException, VehicleDocumentType>> CreateEntity(
            CreateVehicleDocumentTypeCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var entity = VehicleDocumentType.New(request.Title);
                entity.CompanyId = currentUser.DictionaryOwner(currentTenant);
                return await repository.AddAsync(entity, cancellationToken);
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                return new VehicleDocumentTypeAlreadyExistsException(VehicleDocumentTypeId.Empty());
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleDocumentTypeException(VehicleDocumentTypeId.Empty(), ex);
            }
        }
    }
}
