using FluentValidation;

namespace Application.Entities.VehicleBrands.Commands
{
    public class CreateVehicleBrandCommandValidator : AbstractValidator<CreateVehicleBrandCommand>
    {
        public CreateVehicleBrandCommandValidator()
        {
            RuleFor(x => x.Title).NotEmpty().MinimumLength(2).MaximumLength(255);
        }
    }

    public class UpdateVehicleBrandCommandValidator : AbstractValidator<UpdateVehicleBrandCommand>
    {
        public UpdateVehicleBrandCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.Title).NotEmpty().MinimumLength(2).MaximumLength(255);
        }
    }

    public class DeleteVehicleBrandCommandValidator : AbstractValidator<DeleteVehicleBrandCommand>
    {
        public DeleteVehicleBrandCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
        }
    }
}
