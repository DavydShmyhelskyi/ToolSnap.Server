using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.VehicleDocuments.Exceptions;
using Domain.Models.Vehicles;
using FluentValidation;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleDocuments.Commands
{
    public record CreateVehicleDocumentCommand : IRequest<Either<VehicleDocumentException, VehicleDocument>>
    {
        public required Guid VehicleId { get; init; }
        public required Guid VehicleDocumentTypeId { get; init; }
        public string? Number { get; init; }
        public DateTime? ValidFrom { get; init; }
        public DateTime? ValidTo { get; init; }
    }

    public record UpdateVehicleDocumentCommand : IRequest<Either<VehicleDocumentException, VehicleDocument>>
    {
        public required Guid Id { get; init; }
        public required Guid VehicleDocumentTypeId { get; init; }
        public string? Number { get; init; }
        public DateTime? ValidFrom { get; init; }
        public DateTime? ValidTo { get; init; }
    }

    public record DeleteVehicleDocumentCommand : IRequest<Either<VehicleDocumentException, VehicleDocument>>
    {
        public required Guid Id { get; init; }
    }

    public class CreateVehicleDocumentCommandHandler(
        IVehicleDocumentRepository repository,
        IVehicleQueries vehicleQueries,
        IVehicleDocumentTypeQueries typeQueries)
        : IRequestHandler<CreateVehicleDocumentCommand, Either<VehicleDocumentException, VehicleDocument>>
    {
        public async Task<Either<VehicleDocumentException, VehicleDocument>> Handle(
            CreateVehicleDocumentCommand request,
            CancellationToken cancellationToken)
        {
            var vehicleId = new VehicleId(request.VehicleId);
            if ((await vehicleQueries.GetByIdAsync(vehicleId, cancellationToken)).IsNone)
                return new VehicleNotFoundForDocumentException(vehicleId);

            var typeId = new VehicleDocumentTypeId(request.VehicleDocumentTypeId);
            if ((await typeQueries.GetByIdAsync(typeId, cancellationToken)).IsNone)
                return new DocumentTypeNotFoundException(typeId);

            try
            {
                var document = VehicleDocument.New(
                    vehicleId, typeId, request.Number, request.ValidFrom, request.ValidTo);

                return await repository.AddAsync(document, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleDocumentException(VehicleDocumentId.Empty(), ex);
            }
        }
    }

    public class UpdateVehicleDocumentCommandHandler(
        IVehicleOperationQueries operationQueries,
        IVehicleDocumentTypeQueries typeQueries,
        IVehicleDocumentRepository repository)
        : IRequestHandler<UpdateVehicleDocumentCommand, Either<VehicleDocumentException, VehicleDocument>>
    {
        public async Task<Either<VehicleDocumentException, VehicleDocument>> Handle(
            UpdateVehicleDocumentCommand request,
            CancellationToken cancellationToken)
        {
            var typeId = new VehicleDocumentTypeId(request.VehicleDocumentTypeId);
            if ((await typeQueries.GetByIdAsync(typeId, cancellationToken)).IsNone)
                return new DocumentTypeNotFoundException(typeId);

            var id = new VehicleDocumentId(request.Id);
            var document = await operationQueries.GetDocumentByIdAsync(id, cancellationToken);

            return await document.MatchAsync(
                entity => UpdateEntity(entity, request, typeId, cancellationToken),
                () => new VehicleDocumentNotFoundException(id));
        }

        private async Task<Either<VehicleDocumentException, VehicleDocument>> UpdateEntity(
            VehicleDocument entity,
            UpdateVehicleDocumentCommand request,
            VehicleDocumentTypeId typeId,
            CancellationToken cancellationToken)
        {
            try
            {
                entity.Update(typeId, request.Number, request.ValidFrom, request.ValidTo);
                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleDocumentException(entity.Id, ex);
            }
        }
    }

    public class DeleteVehicleDocumentCommandHandler(
        IVehicleOperationQueries operationQueries,
        IVehicleDocumentRepository repository)
        : IRequestHandler<DeleteVehicleDocumentCommand, Either<VehicleDocumentException, VehicleDocument>>
    {
        public async Task<Either<VehicleDocumentException, VehicleDocument>> Handle(
            DeleteVehicleDocumentCommand request,
            CancellationToken cancellationToken)
        {
            var id = new VehicleDocumentId(request.Id);
            var document = await operationQueries.GetDocumentByIdAsync(id, cancellationToken);

            return await document.MatchAsync(
                entity => DeleteEntity(entity, cancellationToken),
                () => new VehicleDocumentNotFoundException(id));
        }

        private async Task<Either<VehicleDocumentException, VehicleDocument>> DeleteEntity(
            VehicleDocument entity,
            CancellationToken cancellationToken)
        {
            try
            {
                return await repository.DeleteAsync(entity, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleDocumentException(entity.Id, ex);
            }
        }
    }

    public class CreateVehicleDocumentCommandValidator : AbstractValidator<CreateVehicleDocumentCommand>
    {
        public CreateVehicleDocumentCommandValidator()
        {
            RuleFor(x => x.VehicleId).NotEmpty();
            RuleFor(x => x.VehicleDocumentTypeId).NotEmpty();
            RuleFor(x => x.Number).MaximumLength(100);
        }
    }

    public class UpdateVehicleDocumentCommandValidator : AbstractValidator<UpdateVehicleDocumentCommand>
    {
        public UpdateVehicleDocumentCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.VehicleDocumentTypeId).NotEmpty();
            RuleFor(x => x.Number).MaximumLength(100);
        }
    }

    public class DeleteVehicleDocumentCommandValidator : AbstractValidator<DeleteVehicleDocumentCommand>
    {
        public DeleteVehicleDocumentCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
        }
    }
}
