using FluentValidation;

namespace Application.Entities.VehicleCouplings.Commands
{
    public class CoupleVehiclesCommandValidator : AbstractValidator<CoupleVehiclesCommand>
    {
        public CoupleVehiclesCommandValidator()
        {
            RuleFor(x => x.TractorVehicleId).NotEmpty();
            RuleFor(x => x.TrailerVehicleId).NotEmpty()
                .NotEqual(x => x.TractorVehicleId);
        }
    }

    public class UncoupleVehiclesCommandValidator : AbstractValidator<UncoupleVehiclesCommand>
    {
        public UncoupleVehiclesCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
        }
    }
}
