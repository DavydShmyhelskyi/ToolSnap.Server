using Application.Entities.ToolAssignments.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace Api.Modules.Errors;

public static class ToolAssignmentErrorFactory
{
    public static ObjectResult ToObjectResult(this ToolAssignmentException error)
        => new(ApiError.From(error))
        {
            StatusCode = error switch
            {
                ToolAssignmentAlreadyExistsException => StatusCodes.Status409Conflict,
                ToolAlreadyTakenException => StatusCodes.Status409Conflict,
                ToolRentedException => StatusCodes.Status409Conflict,
                ToolAssignmentEvidenceException => StatusCodes.Status400BadRequest,
                ToolUnavailableException => StatusCodes.Status409Conflict,
                ToolAssignmentNotFoundException => StatusCodes.Status404NotFound,
                ToolAssignmentAlreadyReturnedException => StatusCodes.Status409Conflict,
                ToolAssignmentDueDateInPastException => StatusCodes.Status400BadRequest,
                PhotosLockedException => StatusCodes.Status409Conflict,
                ToolAssignmentNotDamagedException => StatusCodes.Status400BadRequest,
                DetectedToolNotFoundForToolAssignmentException => StatusCodes.Status404NotFound,
                ToolNotFoundForToolAssignmentException => StatusCodes.Status404NotFound,
                UserNotFoundForToolAssignmentException => StatusCodes.Status404NotFound,
                LocationNotFoundForToolAssignmentException => StatusCodes.Status404NotFound,
                UnhandledToolAssignmentException => StatusCodes.Status500InternalServerError,
                _ => throw new NotImplementedException("Tool assignment error handler not implemented")
            }
        };
}