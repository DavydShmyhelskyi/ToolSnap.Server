using FluentValidation;

namespace Application.Entities.Vehicles.Commands
{
    public class CreateVehicleCommandValidator : AbstractValidator<CreateVehicleCommand>
    {
        public CreateVehicleCommandValidator()
        {
            RuleFor(x => x.VehicleCategoryId).NotEmpty();
            RuleFor(x => x.VehicleStatusId).NotEmpty();
            RuleFor(x => x.PlateNumber).MaximumLength(32);
            RuleFor(x => x.Vin).MaximumLength(32);
            RuleFor(x => x.YearMade!.Value)
                .InclusiveBetween(1950, 2100)
                .When(x => x.YearMade.HasValue);
            RuleFor(x => x.Price).GreaterThanOrEqualTo(0);
        }
    }

    public class UpdateVehicleCommandValidator : AbstractValidator<UpdateVehicleCommand>
    {
        public UpdateVehicleCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.PlateNumber).MaximumLength(32);
            RuleFor(x => x.Vin).MaximumLength(32);
            RuleFor(x => x.YearMade!.Value)
                .InclusiveBetween(1950, 2100)
                .When(x => x.YearMade.HasValue);
            RuleFor(x => x.Price).GreaterThanOrEqualTo(0);
        }
    }

    public class ChangeVehicleStatusCommandValidator : AbstractValidator<ChangeVehicleStatusCommand>
    {
        public ChangeVehicleStatusCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.VehicleStatusId).NotEmpty();
        }
    }

    public class DeleteVehicleCommandValidator : AbstractValidator<DeleteVehicleCommand>
    {
        public DeleteVehicleCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
        }
    }
}
