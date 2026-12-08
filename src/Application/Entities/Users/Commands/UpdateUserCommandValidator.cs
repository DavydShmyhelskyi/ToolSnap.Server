using Domain.Models.Users;
using FluentValidation;

namespace Application.Entities.Users.Commands
{
    public class UpdateUserCommandValidator : AbstractValidator<UpdateUserCommand>
    {
        public UpdateUserCommandValidator()
        {
            RuleFor(x => x.UserId)
                .NotEmpty().WithMessage("User ID must be provided.");

            RuleFor(x => x.FullName)
                .NotEmpty().WithMessage("Full name is required.")
                .MaximumLength(100).WithMessage("Full name must not exceed 100 characters.");

            RuleFor(x => x.Email)
                .EmailAddress().WithMessage("Email must be a valid email address.")
                .MaximumLength(150).WithMessage("Email must not exceed 150 characters.")
                .When(x => !string.IsNullOrWhiteSpace(x.Email));

            RuleFor(x => x.Username)
                .Must(u => Logins.IsValidUsername(u!))
                .WithMessage("Ім'я користувача: 3–32 латинські літери, цифри, крапка, дефіс чи підкреслення; перша — літера.")
                .When(x => !string.IsNullOrWhiteSpace(x.Username));

            RuleFor(x => x.Phone)
                .Must(p => Logins.NormalizePhone(p!) is not null)
                .WithMessage("Телефон: наприклад +380671234567 або 0671234567.")
                .When(x => !string.IsNullOrWhiteSpace(x.Phone));
        }
    }
}