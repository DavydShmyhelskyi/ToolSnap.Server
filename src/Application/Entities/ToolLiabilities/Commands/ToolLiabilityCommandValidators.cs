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

    public class CreateToolLiabilityCommandValidator : AbstractValidator<CreateToolLiabilityCommand>
    {
        public CreateToolLiabilityCommandValidator()
        {
            RuleFor(x => x.ToolAssignmentId).NotEmpty();
            RuleFor(x => x.CompensationAmount!.Value)
                .GreaterThanOrEqualTo(0).When(x => x.CompensationAmount.HasValue);
            RuleFor(x => x.Note).MaximumLength(1000);
        }
    }

    public class UpdateToolLiabilityCommandValidator : AbstractValidator<UpdateToolLiabilityCommand>
    {
        public UpdateToolLiabilityCommandValidator()
        {
            RuleFor(x => x.ToolLiabilityId).NotEmpty();
            RuleFor(x => x.CompensationAmount).GreaterThanOrEqualTo(0);
            RuleFor(x => x.Note).MaximumLength(1000);
        }
    }

    public class DeleteToolLiabilityCommandValidator : AbstractValidator<DeleteToolLiabilityCommand>
    {
        public DeleteToolLiabilityCommandValidator()
        {
            RuleFor(x => x.ToolLiabilityId).NotEmpty();
        }
    }

    public class RejectToolLiabilityDamageCommandValidator : AbstractValidator<RejectToolLiabilityDamageCommand>
    {
        public RejectToolLiabilityDamageCommandValidator()
        {
            RuleFor(x => x.ToolLiabilityId).NotEmpty();
            RuleFor(x => x.Note).MaximumLength(1000);
        }
    }

    public class RejectToolLiabilityClaimCommandValidator : AbstractValidator<RejectToolLiabilityClaimCommand>
    {
        public RejectToolLiabilityClaimCommandValidator()
        {
            RuleFor(x => x.ToolLiabilityId).NotEmpty();
            RuleFor(x => x.Note).MaximumLength(1000);
        }
    }

    public class SubmitToolLiabilityClaimCommandValidator : AbstractValidator<SubmitToolLiabilityClaimCommand>
    {
        public SubmitToolLiabilityClaimCommandValidator()
        {
            RuleFor(x => x.ToolLiabilityId).NotEmpty();
            RuleFor(x => x.Description).NotEmpty().MaximumLength(1000);
            RuleFor(x => x.OriginalName).NotEmpty().MaximumLength(255);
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
