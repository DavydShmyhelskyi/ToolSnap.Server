using FluentValidation;

namespace Application.Entities.VehicleStatuses.Commands
{
    public class CreateVehicleStatusCommandValidator : AbstractValidator<CreateVehicleStatusCommand>
    {
        public CreateVehicleStatusCommandValidator()
        {
            RuleFor(x => x.Title).NotEmpty().MinimumLength(2).MaximumLength(255);
        }
    }

    public class UpdateVehicleStatusCommandValidator : AbstractValidator<UpdateVehicleStatusCommand>
    {
        public UpdateVehicleStatusCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.Title).NotEmpty().MinimumLength(2).MaximumLength(255);
        }
    }

    public class DeleteVehicleStatusCommandValidator : AbstractValidator<DeleteVehicleStatusCommand>
    {
        public DeleteVehicleStatusCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
        }
    }
}
