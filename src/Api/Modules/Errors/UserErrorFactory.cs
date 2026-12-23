using Application.Entities.Users.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace Api.Modules.Errors;

public static class UserErrorFactory
{
    public static ObjectResult ToObjectResult(this UserException error)
        => new(ApiError.From(error))
        {
            StatusCode = error switch
            {
                UserAlreadyExistsException => StatusCodes.Status409Conflict,
                LoginTakenException => StatusCodes.Status409Conflict,
                UserInUseException => StatusCodes.Status409Conflict,
                LoginRequiredException => StatusCodes.Status400BadRequest,
                UserActionForbiddenException => StatusCodes.Status403Forbidden,
                UserNotFoundException => StatusCodes.Status404NotFound,
                UserSessionNotFoundException => StatusCodes.Status404NotFound,
                RoleNotFoundForUserException => StatusCodes.Status404NotFound,
                InvalidPasswordException => StatusCodes.Status400BadRequest,
                TooManyPasswordAttemptsException => StatusCodes.Status429TooManyRequests,
                InvalidUserPasswordException => StatusCodes.Status400BadRequest,
                InactiveUserException => StatusCodes.Status400BadRequest,
                UnhandledUserException => StatusCodes.Status500InternalServerError,
                _ => throw new NotImplementedException("User error handler not implemented")
            }
        };
}
