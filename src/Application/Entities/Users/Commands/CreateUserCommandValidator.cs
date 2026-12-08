using Domain.Models.Users;
using FluentValidation;

namespace Application.Entities.Users.Commands
{
    public class CreateUserCommandValidator : AbstractValidator<CreateUserCommand>
    {
        public CreateUserCommandValidator()
        {
            RuleFor(x => x.FullName)
                .NotEmpty().WithMessage("Full name is required.")
                .MaximumLength(100).WithMessage("Full name must not exceed 100 characters.");

            RuleFor(x => x.Username)
                .Must(u => !string.IsNullOrWhiteSpace(u) && Logins.IsValidUsername(u))
                .WithMessage("Ім'я користувача: 3–32 латинські літери, цифри, крапка, дефіс чи підкреслення; перша — літера.");

            RuleFor(x => x.Email)
                .EmailAddress().WithMessage("Email must be a valid email address.")
                .MaximumLength(150).WithMessage("Email must not exceed 150 characters.")
                .When(x => !string.IsNullOrWhiteSpace(x.Email));

            RuleFor(x => x.Phone)
                .Must(p => Logins.NormalizePhone(p!) is not null)
                .WithMessage("Телефон: наприклад +380671234567 або 0671234567.")
                .When(x => !string.IsNullOrWhiteSpace(x.Phone));

            RuleFor(x => x.RoleId)
                .NotEmpty().WithMessage("Role ID is required.");
        }
    }
}
