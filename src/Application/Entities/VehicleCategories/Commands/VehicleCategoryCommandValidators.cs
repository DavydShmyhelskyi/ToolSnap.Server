using FluentValidation;

namespace Application.Entities.VehicleCategories.Commands
{
    public class CreateVehicleCategoryCommandValidator : AbstractValidator<CreateVehicleCategoryCommand>
    {
        public CreateVehicleCategoryCommandValidator()
        {
            RuleFor(x => x.Title).NotEmpty().MinimumLength(2).MaximumLength(255);
        }
    }

    public class UpdateVehicleCategoryCommandValidator : AbstractValidator<UpdateVehicleCategoryCommand>
    {
        public UpdateVehicleCategoryCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.Title).NotEmpty().MinimumLength(2).MaximumLength(255);
        }
    }

    public class DeleteVehicleCategoryCommandValidator : AbstractValidator<DeleteVehicleCategoryCommand>
    {
        public DeleteVehicleCategoryCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
        }
    }
}
