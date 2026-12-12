using Application.Entities.Models.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace Api.Modules.Errors;

public static class ModelErrorFactory
{
    public static ObjectResult ToObjectResult(this ModelException error)
        => new(ApiError.From(error))
        {
            StatusCode = error switch
            {
                ModelAlreadyExistsException => StatusCodes.Status409Conflict,
                ToolTypeNotFoundForModelException => StatusCodes.Status404NotFound,
                ModelNotFoundException => StatusCodes.Status404NotFound,
                BrandNotFoundForModelException => StatusCodes.Status404NotFound,
                UnhandledModelException => StatusCodes.Status500InternalServerError,
                _ => throw new NotImplementedException("Model error handler not implemented")
            }
        };
}