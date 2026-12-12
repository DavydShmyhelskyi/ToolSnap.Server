using Application.Entities.DetectedTools.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace Api.Modules.Errors;

public static class DetectedToolErrorFactory
{
    public static ObjectResult ToObjectResult(this DetectedToolException error)
        => new(ApiError.From(error))
        {
            StatusCode = error switch
            {
                DetectedToolNotFoundException => StatusCodes.Status404NotFound,
                PhotoSessionNotFoundForDetectedToolException => StatusCodes.Status404NotFound,
                ToolTypeNotFoundForDetectedToolException => StatusCodes.Status404NotFound,
                BrandNotFoundForDetectedToolException => StatusCodes.Status404NotFound,
                ModelNotFoundForDetectedToolException => StatusCodes.Status404NotFound,
                ModelMismatchForDetectedToolException => StatusCodes.Status400BadRequest,
                UnhandledDetectedToolException => StatusCodes.Status500InternalServerError,
                _ => throw new NotImplementedException("DetectedTool error handler not implemented")
            }
        };
}
