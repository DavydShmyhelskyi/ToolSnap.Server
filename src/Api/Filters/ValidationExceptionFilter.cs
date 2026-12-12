using Application.Common.Localization;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Api.Filters;

public record ValidationRefusal(
    string Code,
    IReadOnlyDictionary<string, string> Params,
    string Message,
    IReadOnlyDictionary<string, string[]> Errors);

public class ValidationExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is ValidationException validationException)
        {
            var errors = validationException.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(e => e.ErrorMessage).ToArray()
                );

            // Код — за першим відомим текстом; для типових повідомлень валідатора — загальний.
            var known = validationException.Errors
                .Select(e => ErrorCodes.OfMessage(e.ErrorMessage))
                .FirstOrDefault(c => c is not null);
            context.Result = new BadRequestObjectResult(new ValidationRefusal(
                known?.Code ?? ErrorCodes.ValidationFailed,
                known?.Params ?? new Dictionary<string, string>(),
                "Validation failed",
                errors));

            context.ExceptionHandled = true;
        }
    }
}