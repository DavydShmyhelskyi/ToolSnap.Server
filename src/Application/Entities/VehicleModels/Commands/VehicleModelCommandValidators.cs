using FluentValidation;

namespace Application.Entities.VehicleModels.Commands
{
    public class CreateVehicleModelCommandValidator : AbstractValidator<CreateVehicleModelCommand>
    {
        public CreateVehicleModelCommandValidator()
        {
            RuleFor(x => x.Title).NotEmpty().MinimumLength(1).MaximumLength(255);
            RuleFor(x => x.VehicleBrandId).NotEmpty();
            RuleFor(x => x.VehicleCategoryId).NotEmpty();
        }
    }

    public class UpdateVehicleModelCommandValidator : AbstractValidator<UpdateVehicleModelCommand>
    {
        public UpdateVehicleModelCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.Title).NotEmpty().MinimumLength(1).MaximumLength(255);
            RuleFor(x => x.VehicleBrandId).NotEmpty();
            RuleFor(x => x.VehicleCategoryId).NotEmpty();
        }
    }

    public class DeleteVehicleModelCommandValidator : AbstractValidator<DeleteVehicleModelCommand>
    {
        public DeleteVehicleModelCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
        }
    }
}
