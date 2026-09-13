using FluentValidation;

namespace Application.Entities.VehicleTransfers.Commands
{
    public class InitiateVehicleTransferCommandValidator : AbstractValidator<InitiateVehicleTransferCommand>
    {
        public InitiateVehicleTransferCommandValidator()
        {
            RuleFor(x => x.VehicleId).NotEmpty();
            RuleFor(x => x.FromUserId).NotEmpty();
            RuleFor(x => x.ToUserId).NotEmpty()
                .NotEqual(x => x.FromUserId).WithMessage("Не можна передати техніку самому собі.");
        }
    }

    public class AcceptVehicleTransferCommandValidator : AbstractValidator<AcceptVehicleTransferCommand>
    {
        public AcceptVehicleTransferCommandValidator()
        {
            RuleFor(x => x.TransferId).NotEmpty();
            RuleFor(x => x.ResponderUserId).NotEmpty();
        }
    }

    public class RejectVehicleTransferCommandValidator : AbstractValidator<RejectVehicleTransferCommand>
    {
        public RejectVehicleTransferCommandValidator()
        {
            RuleFor(x => x.TransferId).NotEmpty();
            RuleFor(x => x.ResponderUserId).NotEmpty();
        }
    }

    public class CancelVehicleTransferCommandValidator : AbstractValidator<CancelVehicleTransferCommand>
    {
        public CancelVehicleTransferCommandValidator()
        {
            RuleFor(x => x.TransferId).NotEmpty();
            RuleFor(x => x.InitiatorUserId).NotEmpty();
        }
    }
}
