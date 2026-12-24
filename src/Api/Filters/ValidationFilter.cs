using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;


namespace Api.Filters
{
    public class ValidationFilter(IServiceProvider serviceProvider) : IAsyncActionFilter
    {
        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            foreach (var argument in context.ActionArguments)
            {
                if (argument.Value == null)
                {
                    continue;
                }

                var argumentType = argument.Value.GetType();
                if (EmptyElement(argument.Value) is { } list)
                {
                    context.Result = Refusal(new ValidationResult(new List<ValidationFailure>
                    {
                        new(list, "Некоректні дані.") { ErrorCode = "NotNullValidator" }
                    }));
                    return;
                }

                var validatorType = typeof(IValidator<>).MakeGenericType(argumentType);

                if (serviceProvider.GetService(validatorType) is IValidator validator)
                {
                    var validationContext = new ValidationContext<object>(argument.Value);
                    var validationResult = await validator.ValidateAsync(validationContext);


                    if (!validationResult.IsValid)
                    {
                        context.Result = Refusal(validationResult);
                        return;
                    }
                }
            }

            await next();
        }

        private static BadRequestObjectResult Refusal(ValidationResult result) => new(new ValidationProblemDetails
        {
            Errors = result.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(e => e.ErrorMessage).ToArray()),
            Title = "Validation Failed",
            Detail = "One or more validation errors occurred.",
            Status = StatusCodes.Status400BadRequest,
            Extensions = { ["fields"] = FieldRefusal.All(result.Errors) }
        });

        /// <summary>
        /// <c>"items": [null]</c> розбирається без помилки, хоча тип елемента не допускає null, а валідатори порожній елемент
        /// пропускають.
        /// </summary>
        private static string? EmptyElement(object body) =>
            body.GetType().Namespace != typeof(DTOs.CreateRentalDto).Namespace
                ? null
                : body.GetType().GetProperties()
                    .FirstOrDefault(p => typeof(IReadOnlyList<object?>).IsAssignableFrom(p.PropertyType)
                                         && ((IReadOnlyList<object?>?)p.GetValue(body))?.Contains(null) == true)?.Name;
    }
}
