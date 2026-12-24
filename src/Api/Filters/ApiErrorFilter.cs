using Api.Modules.Errors;
using Application.Common.Localization;
using Application.Common.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Api.Filters;

/// <summary>
/// Відмови, які контролери й фільтри віддають рядком чи <see cref="ProblemDetails"/>, теж
/// отримують код і параметри: клієнт підставляє текст мовою користувача.
/// </summary>
public class ApiErrorFilter : IAlwaysRunResultFilter
{
    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is not ObjectResult result) return;
        var status = result.StatusCode ?? (result.Value as ProblemDetails)?.Status ?? StatusCodes.Status200OK;
        if (status < StatusCodes.Status400BadRequest) return;

        switch (result.Value)
        {
            case ApiError { Message: InvalidValueViolation.Message }:
                result.StatusCode = StatusCodes.Status400BadRequest;
                break;
            case string message:
                context.Result = new ObjectResult(ApiError.From(message, status)) { StatusCode = status };
                break;
            case ValidationProblemDetails validation:
                Extend(validation, validation.Errors.Values.SelectMany(v => v).FirstOrDefault(),
                    ErrorCodes.ValidationFailed);
                break;
            case ProblemDetails problem:
                Extend(problem, problem.Detail ?? problem.Title, ApiError.FallbackCode(status));
                break;
        }
    }

    public void OnResultExecuted(ResultExecutedContext context)
    {
    }

    private static void Extend(ProblemDetails problem, string? message, string fallbackCode)
    {
        var known = message is null ? null : ErrorCodes.OfMessage(message);
        problem.Extensions["code"] = known?.Code ?? fallbackCode;
        problem.Extensions["params"] = known?.Params ?? new Dictionary<string, string>();
        problem.Extensions["message"] = message ?? problem.Title;
    }
}
