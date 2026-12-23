using Domain.Models.Roles;
using Domain.Models.Users;

namespace Application.Entities.Authentication.Exceptions
{
    public abstract class AuthenticationException(string message, Exception? innerException = null)
        : Exception(message, innerException);

    public class InvalidCredentialsException()
        : AuthenticationException("Invalid email or password.");

    public class TooManyAttemptsException()
        : AuthenticationException("Забагато спроб. Спробуйте трохи пізніше.");

    public class CompanyNameTakenException()
        : AuthenticationException("Компанія з такою назвою вже зареєстрована. Уточніть назву.");

    public class EmailAlreadyExistsException(string email)
        : AuthenticationException($"User with email '{email}' already exists.");

    public class UserNotActiveException(UserId userId)
        : AuthenticationException($"User with id '{userId}' is not active.");

    public class RoleNotFoundForAuthenticationException(RoleId roleId)
        : AuthenticationException($"Role with id '{roleId}' was not found.");

    public class DefaultRoleNotFoundException()
        : AuthenticationException("Default 'User' role not found in the system.");

    public class InvalidRefreshTokenException()
        : AuthenticationException("Invalid refresh token.");

    public class RefreshTokenExpiredException()
        : AuthenticationException("Refresh token has expired.");

    public class AdminPasswordLoginDisabledException()
        : AuthenticationException("У панель входять за кодом із мобільного застосунку.");

    public class SubscriptionRequiredException()
        : AuthenticationException("Панель адміністратора відкривається після оплати підписки.");

    public class SessionDisabledException()
        : AuthenticationException("Цей пристрій вимкнено.");

    public class AdminPanelForbiddenException()
        : AuthenticationException("Немає доступу до панелі.");

    public class UnhandledAuthenticationException(Exception? innerException = null)
        : AuthenticationException("An unexpected error occurred during authentication.", innerException);
}