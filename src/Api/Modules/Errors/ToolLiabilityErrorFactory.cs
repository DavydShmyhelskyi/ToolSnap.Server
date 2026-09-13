using Application.Entities.ToolLiabilities.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace Api.Modules.Errors;

public static class ToolLiabilityErrorFactory
{
    public static ObjectResult ToObjectResult(this ToolLiabilityException error)
        => new(error.Message)
        {
            StatusCode = error switch
            {
                ToolLiabilityNotFoundException => StatusCodes.Status404NotFound,
                ToolLiabilityNotFoundForAssignmentException => StatusCodes.Status404NotFound,
                ToolLiabilityAlreadyClosedException => StatusCodes.Status409Conflict,
                UnhandledToolLiabilityException => StatusCodes.Status500InternalServerError,
                _ => throw new NotImplementedException("ToolLiability error handler not implemented")
            }
        };
}
