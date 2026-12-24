using System.Text.Json;
using System.Globalization;
using FluentValidation.Results;
using Application.Common.Localization;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Api.Filters;

public record ValidationRefusal(
    string Code,
    IReadOnlyDictionary<string, string> Params,
    string Message,
    IReadOnlyDictionary<string, string[]> Errors,
    IReadOnlyList<FieldRefusal> Fields);

/// <summary>Яке поле й чому не прийнято: клієнт складає текст мовою користувача, а не показує англійський.</summary>
/// <param name="Rule"><c>required</c>, <c>too_long</c>, <c>too_short</c>, <c>range</c>, <c>format</c> або <c>invalid</c>.</param>
public record FieldRefusal(string Field, string Rule, IReadOnlyDictionary<string, string> Params)
{
    public static IReadOnlyList<FieldRefusal> All(IEnumerable<ValidationFailure> failures) =>
        failures.Select(From).DistinctBy(f => (f.Field, f.Rule)).ToList();

    private static FieldRefusal From(ValidationFailure failure)
    {
        // «Items[2].Title» — це та сама «title».
        var name = failure.PropertyName.Split('.')[^1].Split('[')[0];
        var values = failure.FormattedMessagePlaceholderValues ?? [];
        Dictionary<string, string> Pick(params (string From, string To)[] names) => names
            .Where(n => values.GetValueOrDefault(n.From) is not null)
            .ToDictionary(n => n.To, n => Convert.ToString(values[n.From], CultureInfo.InvariantCulture)!);

        var (rule, parameters) = failure.ErrorCode switch
        {
            "NotEmptyValidator" or "NotNullValidator" => ("required", Pick()),
            "MaximumLengthValidator" => ("too_long", Pick(("MaxLength", "max"))),
            "MinimumLengthValidator" => ("too_short", Pick(("MinLength", "min"))),
            "InclusiveBetweenValidator" => ("range", Pick(("From", "min"), ("To", "max"))),
            "GreaterThanOrEqualValidator" => ("range", Pick(("ComparisonValue", "min"))),
            "LessThanOrEqualValidator" => ("range", Pick(("ComparisonValue", "max"))),
            "EmailValidator" or "RegularExpressionValidator" => ("format", Pick()),
            _ => ("invalid", Pick())
        };
        return new FieldRefusal(JsonNamingPolicy.CamelCase.ConvertName(name), rule, parameters);
    }
}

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
                errors,
                FieldRefusal.All(validationException.Errors)));

            context.ExceptionHandled = true;
        }
    }
}