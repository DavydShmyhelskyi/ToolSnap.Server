using FluentValidation;

namespace Application.Entities.FuelLogs.Commands
{
    public class CreateFuelLogCommandValidator : AbstractValidator<CreateFuelLogCommand>
    {
        public CreateFuelLogCommandValidator()
        {
            RuleFor(x => x.VehicleId).NotEmpty();
            RuleFor(x => x.UserId).NotEmpty();
            RuleFor(x => x.FuelKind).IsInEnum().WithMessage("Невідомий вид пального.");
            RuleFor(x => x.Liters).GreaterThan(0);
            RuleFor(x => x.Amount).GreaterThanOrEqualTo(0);
            RuleFor(x => x.OriginalName).NotEmpty().WithMessage("Потрібне фото чека.");
            RuleFor(x => x.Note).MaximumLength(1000);
        }
    }

    public class ApproveFuelLogCommandValidator : AbstractValidator<ApproveFuelLogCommand>
    {
        public ApproveFuelLogCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.ApprovedByUserId).NotEmpty();
        }
    }

    public class RejectFuelLogCommandValidator : AbstractValidator<RejectFuelLogCommand>
    {
        public RejectFuelLogCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.ApprovedByUserId).NotEmpty();
            RuleFor(x => x.Note).MaximumLength(1000);
        }
    }
}
