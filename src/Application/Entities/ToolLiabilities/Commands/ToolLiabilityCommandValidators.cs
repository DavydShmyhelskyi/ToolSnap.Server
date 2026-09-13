using FluentValidation;

namespace Application.Entities.ToolLiabilities.Commands
{
    public class MarkToolLiabilityDamagedCommandValidator : AbstractValidator<MarkToolLiabilityDamagedCommand>
    {
        public MarkToolLiabilityDamagedCommandValidator()
        {
            RuleFor(x => x.ToolLiabilityId).NotEmpty();
            RuleFor(x => x.CompensationAmount!.Value)
                .GreaterThanOrEqualTo(0).When(x => x.CompensationAmount.HasValue);
            RuleFor(x => x.Note).MaximumLength(1000);
        }
    }

    public class MarkToolLiabilityLostCommandValidator : AbstractValidator<MarkToolLiabilityLostCommand>
    {
        public MarkToolLiabilityLostCommandValidator()
        {
            RuleFor(x => x.ToolLiabilityId).NotEmpty();
            RuleFor(x => x.CompensationAmount!.Value)
                .GreaterThanOrEqualTo(0).When(x => x.CompensationAmount.HasValue);
            RuleFor(x => x.Note).MaximumLength(1000);
        }
    }

    public class CompensateToolLiabilityCommandValidator : AbstractValidator<CompensateToolLiabilityCommand>
    {
        public CompensateToolLiabilityCommandValidator()
        {
            RuleFor(x => x.ToolLiabilityId).NotEmpty();
            RuleFor(x => x.Amount!.Value)
                .GreaterThanOrEqualTo(0).When(x => x.Amount.HasValue);
            RuleFor(x => x.Note).MaximumLength(1000);
        }
    }

    public class WriteOffToolLiabilityCommandValidator : AbstractValidator<WriteOffToolLiabilityCommand>
    {
        public WriteOffToolLiabilityCommandValidator()
        {
            RuleFor(x => x.ToolLiabilityId).NotEmpty();
            RuleFor(x => x.Note).MaximumLength(1000);
        }
    }
}
