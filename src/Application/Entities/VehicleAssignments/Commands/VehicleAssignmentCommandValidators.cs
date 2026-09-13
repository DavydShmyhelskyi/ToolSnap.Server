using FluentValidation;

namespace Application.Entities.VehicleAssignments.Commands
{
    public class CreateVehicleAssignmentCommandValidator : AbstractValidator<CreateVehicleAssignmentCommand>
    {
        public CreateVehicleAssignmentCommandValidator()
        {
            RuleFor(x => x.VehicleId).NotEmpty();
            RuleFor(x => x.UserId).NotEmpty();
            RuleFor(x => x.TakenLocationId).NotEmpty();
        }
    }

    public class ReturnVehicleAssignmentCommandValidator : AbstractValidator<ReturnVehicleAssignmentCommand>
    {
        public ReturnVehicleAssignmentCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.ReturnedLocationId).NotEmpty();
        }
    }

    public class SetVehicleAssignmentDueCommandValidator : AbstractValidator<SetVehicleAssignmentDueCommand>
    {
        public SetVehicleAssignmentDueCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
        }
    }
}
