using Application.Entities.ToolLiabilities.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace Api.Modules.Errors;

public static class ToolLiabilityErrorFactory
{
    public static ObjectResult ToObjectResult(this ToolLiabilityException error)
        => new(ApiError.From(error))
        {
            StatusCode = error switch
            {
                ToolLiabilityNotFoundException => StatusCodes.Status404NotFound,
                ToolLiabilityNotFoundForAssignmentException => StatusCodes.Status404NotFound,
                ToolLiabilityAlreadyClosedException => StatusCodes.Status409Conflict,
                ToolLiabilityAssignmentNotFoundException => StatusCodes.Status404NotFound,
                ToolLiabilityAlreadyOpenException => StatusCodes.Status409Conflict,
                ToolLiabilityNotPendingDamageException => StatusCodes.Status409Conflict,
                ToolLiabilityNotEditableException => StatusCodes.Status409Conflict,
                ToolLiabilityNotDebtException => StatusCodes.Status409Conflict,
                ToolLiabilityClaimAlreadyPendingException => StatusCodes.Status409Conflict,
                ToolLiabilityNoPendingClaimException => StatusCodes.Status409Conflict,
                UnhandledToolLiabilityException => StatusCodes.Status500InternalServerError,
                _ => throw new NotImplementedException("ToolLiability error handler not implemented")
            }
        };
}
