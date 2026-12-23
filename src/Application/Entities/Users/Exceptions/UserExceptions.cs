using Domain.Models.Roles;
using Domain.Models.Users;

namespace Application.Entities.Users.Exceptions
{
    public abstract class UserException(UserId? id, string message, Exception? innerException = null)
        : Exception(message, innerException)
    {
        public UserId UserId { get; } = id;
    }

    public class UserNotFoundException()
        : UserException(null, $"User not found.");

    public class UserAlreadyExistsException(UserId id)
        : UserException(id, $"User with id '{id}' already exists.");

    public class LoginTakenException(LoginKind kind)
        : UserException(UserId.Empty(), kind switch
        {
            LoginKind.Email => "Такий email уже зайнятий.",
            LoginKind.Phone => "Такий телефон уже зайнятий.",
            _ => "Таке ім'я користувача вже зайняте."
        });

    public class LoginRequiredException()
        : UserException(UserId.Empty(), "Вкажіть email, телефон або ім'я користувача.");

    public class UserSessionNotFoundException()
        : UserException(UserId.Empty(), "Такої сесії немає.");

    /// <summary>Користувача не можна видалити: на нього посилаються видачі, передачі чи інші записи.</summary>
    public class UserInUseException(UserId id)
        : UserException(id,
            "Користувач використовується в історії (видачі, передачі, заправки тощо), тому видалити його не можна. Деактивуйте його.");

    public class UserActionForbiddenException(string reason)
        : UserException(UserId.Empty(), reason);

    public class RoleNotFoundForUserException(RoleId roleId)
        : UserException(UserId.Empty(), $"Role with id '{roleId}' was not found. Cannot create user.")
    {
        public RoleId RoleId { get; } = roleId;
    }

    public class TooManyPasswordAttemptsException(UserId id)
        : UserException(id, "Забагато спроб. Спробуйте трохи пізніше.");

    public class InvalidUserPasswordException(UserId id)
        : UserException(id, $"Invalid password for user with id '{id}'.");

    public class UnhandledUserException(UserId id, Exception? innerException = null)
        : UserException(id, "Unexpected error occured", innerException);

    public class InvalidPasswordException(UserId id)
        : UserException(id, $"Invalid password for user with id '{id}'.");

    public class InactiveUserException(UserId id)
        : UserException(id, $"User with id '{id}' is inactive.");
}