using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Application.Entities.VehicleDocumentTypes.Exceptions;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleDocumentTypes.Commands
{
    public record DeleteVehicleDocumentTypeCommand : IRequest<Either<VehicleDocumentTypeException, VehicleDocumentType>>
    {
        public required Guid Id { get; init; }
    }

    public class DeleteVehicleDocumentTypeCommandHandler(
        IVehicleDocumentTypeQueries queries,
        IVehicleDocumentTypeRepository repository)
        : IRequestHandler<DeleteVehicleDocumentTypeCommand, Either<VehicleDocumentTypeException, VehicleDocumentType>>
    {
        public async Task<Either<VehicleDocumentTypeException, VehicleDocumentType>> Handle(
            DeleteVehicleDocumentTypeCommand request,
            CancellationToken cancellationToken)
        {
            var id = new VehicleDocumentTypeId(request.Id);
            var entity = await queries.GetByIdAsync(id, cancellationToken);

            return await entity.MatchAsync(
                found => DeleteEntity(found, cancellationToken),
                () => new VehicleDocumentTypeNotFoundException(id));
        }

        private async Task<Either<VehicleDocumentTypeException, VehicleDocumentType>> DeleteEntity(
            VehicleDocumentType entity,
            CancellationToken cancellationToken)
        {
            try
            {
                return await repository.DeleteAsync(entity, cancellationToken);
            }
            catch (Exception ex) when (ForeignKeyViolation.Is(ex))
            {
                // Довідник використовується - видаляти не можна.
                return new VehicleDocumentTypeInUseException(entity.Id);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleDocumentTypeException(entity.Id, ex);
            }
        }
    }
}
