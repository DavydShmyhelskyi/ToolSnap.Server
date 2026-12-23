using Application.Entities.Authentication.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace Api.Modules.Errors;

public static class AuthenticationErrorFactory
{
    public static ObjectResult ToObjectResult(this AuthenticationException error)
        => new(ApiError.From(error))
        {
            StatusCode = error switch
            {
                InvalidCredentialsException => StatusCodes.Status401Unauthorized,
                TooManyAttemptsException => StatusCodes.Status429TooManyRequests,
                CompanyNameTakenException => StatusCodes.Status409Conflict,
                EmailAlreadyExistsException => StatusCodes.Status409Conflict,
                UserNotActiveException => StatusCodes.Status403Forbidden,
                AdminPanelForbiddenException => StatusCodes.Status403Forbidden,
                SessionDisabledException => StatusCodes.Status403Forbidden,
                SubscriptionRequiredException => StatusCodes.Status402PaymentRequired,
                AdminPasswordLoginDisabledException => StatusCodes.Status403Forbidden,
                RoleNotFoundForAuthenticationException => StatusCodes.Status404NotFound,
                DefaultRoleNotFoundException => StatusCodes.Status500InternalServerError,
                InvalidRefreshTokenException => StatusCodes.Status401Unauthorized,
                RefreshTokenExpiredException => StatusCodes.Status401Unauthorized,
                UnhandledAuthenticationException => StatusCodes.Status500InternalServerError,
                _ => throw new NotImplementedException("Authentication error handler not implemented")
            }
        };
}