using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.VehicleMaintenances.Exceptions;
using Domain.Models.Users;
using Domain.Models.Vehicles;
using FluentValidation;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleMaintenances.Commands
{
    public record CreateVehicleMaintenanceCommand : IRequest<Either<VehicleMaintenanceException, VehicleMaintenance>>
    {
        public required Guid VehicleId { get; init; }
        public required VehicleMaintenanceKind Kind { get; init; }
        public required DateTime PerformedAt { get; init; }
        public decimal Cost { get; init; }

        /// <summary>Пробіг або мотогодини на момент робіт.</summary>
        public int? UsageAtEvent { get; init; }
        public string? Note { get; init; }
        public DateTime? NextDueAt { get; init; }
        public int? NextDueUsage { get; init; }
        public Guid? CreatedByUserId { get; init; }
    }

    public record UpdateVehicleMaintenanceCommand : IRequest<Either<VehicleMaintenanceException, VehicleMaintenance>>
    {
        public required Guid Id { get; init; }
        public required VehicleMaintenanceKind Kind { get; init; }
        public required DateTime PerformedAt { get; init; }
        public decimal Cost { get; init; }
        public int? UsageAtEvent { get; init; }
        public string? Note { get; init; }
        public DateTime? NextDueAt { get; init; }
        public int? NextDueUsage { get; init; }
    }

    public record DeleteVehicleMaintenanceCommand : IRequest<Either<VehicleMaintenanceException, VehicleMaintenance>>
    {
        public required Guid Id { get; init; }
    }

    public class CreateVehicleMaintenanceCommandHandler(
        IVehicleMaintenanceRepository repository,
        IVehicleQueries vehicleQueries)
        : IRequestHandler<CreateVehicleMaintenanceCommand, Either<VehicleMaintenanceException, VehicleMaintenance>>
    {
        public async Task<Either<VehicleMaintenanceException, VehicleMaintenance>> Handle(
            CreateVehicleMaintenanceCommand request,
            CancellationToken cancellationToken)
        {
            var vehicleId = new VehicleId(request.VehicleId);
            if ((await vehicleQueries.GetByIdAsync(vehicleId, cancellationToken)).IsNone)
                return new VehicleNotFoundForMaintenanceException(vehicleId);

            try
            {
                var entity = VehicleMaintenance.New(
                    vehicleId,
                    request.Kind,
                    request.PerformedAt,
                    request.Cost,
                    request.UsageAtEvent,
                    request.Note,
                    request.NextDueAt,
                    request.NextDueUsage,
                    request.CreatedByUserId.HasValue ? new UserId(request.CreatedByUserId.Value) : null);

                return await repository.AddAsync(entity, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleMaintenanceException(VehicleMaintenanceId.Empty(), ex);
            }
        }
    }

    public class UpdateVehicleMaintenanceCommandHandler(
        IVehicleOperationQueries operationQueries,
        IVehicleMaintenanceRepository repository)
        : IRequestHandler<UpdateVehicleMaintenanceCommand, Either<VehicleMaintenanceException, VehicleMaintenance>>
    {
        public async Task<Either<VehicleMaintenanceException, VehicleMaintenance>> Handle(
            UpdateVehicleMaintenanceCommand request,
            CancellationToken cancellationToken)
        {
            var id = new VehicleMaintenanceId(request.Id);
            var entity = await operationQueries.GetMaintenanceByIdAsync(id, cancellationToken);

            return await entity.MatchAsync(
                found => UpdateEntity(found, request, cancellationToken),
                () => new VehicleMaintenanceNotFoundException(id));
        }

        private async Task<Either<VehicleMaintenanceException, VehicleMaintenance>> UpdateEntity(
            VehicleMaintenance entity,
            UpdateVehicleMaintenanceCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                entity.Update(
                    request.Kind,
                    request.PerformedAt,
                    request.Cost,
                    request.UsageAtEvent,
                    request.Note,
                    request.NextDueAt,
                    request.NextDueUsage);

                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleMaintenanceException(entity.Id, ex);
            }
        }
    }

    public class DeleteVehicleMaintenanceCommandHandler(
        IVehicleOperationQueries operationQueries,
        IVehicleMaintenanceRepository repository)
        : IRequestHandler<DeleteVehicleMaintenanceCommand, Either<VehicleMaintenanceException, VehicleMaintenance>>
    {
        public async Task<Either<VehicleMaintenanceException, VehicleMaintenance>> Handle(
            DeleteVehicleMaintenanceCommand request,
            CancellationToken cancellationToken)
        {
            var id = new VehicleMaintenanceId(request.Id);
            var entity = await operationQueries.GetMaintenanceByIdAsync(id, cancellationToken);

            return await entity.MatchAsync(
                found => DeleteEntity(found, cancellationToken),
                () => new VehicleMaintenanceNotFoundException(id));
        }

        private async Task<Either<VehicleMaintenanceException, VehicleMaintenance>> DeleteEntity(
            VehicleMaintenance entity,
            CancellationToken cancellationToken)
        {
            try
            {
                return await repository.DeleteAsync(entity, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleMaintenanceException(entity.Id, ex);
            }
        }
    }

    public class CreateVehicleMaintenanceCommandValidator : AbstractValidator<CreateVehicleMaintenanceCommand>
    {
        public CreateVehicleMaintenanceCommandValidator()
        {
            RuleFor(x => x.VehicleId).NotEmpty();
            RuleFor(x => x.Cost).GreaterThanOrEqualTo(0);
            RuleFor(x => x.UsageAtEvent!.Value).GreaterThanOrEqualTo(0).When(x => x.UsageAtEvent.HasValue);
            RuleFor(x => x.Note).MaximumLength(1000);
        }
    }

    public class UpdateVehicleMaintenanceCommandValidator : AbstractValidator<UpdateVehicleMaintenanceCommand>
    {
        public UpdateVehicleMaintenanceCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.Cost).GreaterThanOrEqualTo(0);
            RuleFor(x => x.UsageAtEvent!.Value).GreaterThanOrEqualTo(0).When(x => x.UsageAtEvent.HasValue);
            RuleFor(x => x.Note).MaximumLength(1000);
        }
    }

    public class DeleteVehicleMaintenanceCommandValidator : AbstractValidator<DeleteVehicleMaintenanceCommand>
    {
        public DeleteVehicleMaintenanceCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
        }
    }
}
