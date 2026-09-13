using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Application.Entities.VehicleDocumentTypes.Exceptions;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleDocumentTypes.Commands
{
    public record UpdateVehicleDocumentTypeCommand : IRequest<Either<VehicleDocumentTypeException, VehicleDocumentType>>
    {
        public required Guid Id { get; init; }
        public required string Title { get; init; }
    }

    public class UpdateVehicleDocumentTypeCommandHandler(
        IVehicleDocumentTypeQueries queries,
        IVehicleDocumentTypeRepository repository)
        : IRequestHandler<UpdateVehicleDocumentTypeCommand, Either<VehicleDocumentTypeException, VehicleDocumentType>>
    {
        public async Task<Either<VehicleDocumentTypeException, VehicleDocumentType>> Handle(
            UpdateVehicleDocumentTypeCommand request,
            CancellationToken cancellationToken)
        {
            var id = new VehicleDocumentTypeId(request.Id);
            var entity = await queries.GetByIdAsync(id, cancellationToken);

            return await entity.MatchAsync(
                found => UpdateEntity(found, request, cancellationToken),
                () => new VehicleDocumentTypeNotFoundException(id));
        }

        private async Task<Either<VehicleDocumentTypeException, VehicleDocumentType>> UpdateEntity(
            VehicleDocumentType entity,
            UpdateVehicleDocumentTypeCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                entity.Update(request.Title);
                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                return new VehicleDocumentTypeAlreadyExistsException(entity.Id);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleDocumentTypeException(entity.Id, ex);
            }
        }
    }
}
