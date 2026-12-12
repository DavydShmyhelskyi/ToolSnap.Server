using Application.Entities.PhotoSessions.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace Api.Modules.Errors;

public static class PhotoSessionErrorFactory
{
    public static ObjectResult ToObjectResult(this PhotoSessionException error)
        => new(ApiError.From(error))
        {
            StatusCode = error switch
            {
                UserNotFoundForPhotoSessionException => StatusCodes.Status404NotFound,
                ActionTypeNotFoundForPhotoSessionException => StatusCodes.Status404NotFound,
                PhotoSessionNotFoundException => StatusCodes.Status404NotFound,
                UnhandledPhotoSessionException => StatusCodes.Status500InternalServerError,
                _ => throw new NotImplementedException("Photo session error handler not implemented")
            }
        };
}