using FluentValidation;

namespace Application.Entities.VehicleDocumentTypes.Commands
{
    public class CreateVehicleDocumentTypeCommandValidator : AbstractValidator<CreateVehicleDocumentTypeCommand>
    {
        public CreateVehicleDocumentTypeCommandValidator()
        {
            RuleFor(x => x.Title).NotEmpty().MinimumLength(2).MaximumLength(255);
        }
    }

    public class UpdateVehicleDocumentTypeCommandValidator : AbstractValidator<UpdateVehicleDocumentTypeCommand>
    {
        public UpdateVehicleDocumentTypeCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.Title).NotEmpty().MinimumLength(2).MaximumLength(255);
        }
    }

    public class DeleteVehicleDocumentTypeCommandValidator : AbstractValidator<DeleteVehicleDocumentTypeCommand>
    {
        public DeleteVehicleDocumentTypeCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
        }
    }
}
