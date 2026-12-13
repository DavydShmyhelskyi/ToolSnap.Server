using Domain.Models.Users;

namespace Application.Common.Email;

public record PendingEmail(string Email, DateTime ExpiresAt);

/// <summary>Відмова — текст із каталогу помилок і HTTP-статус.</summary>
public record EmailChangeResult(PendingEmail? Pending, string? Error = null, int Status = 200);

public interface IEmailChange
{
    Task<PendingEmail?> PendingAsync(UserId userId, CancellationToken cancellationToken);

    /// <param name="linkBase">Адреса API із запиту: годиться лише для постачальника <c>log</c>.</param>
    Task<EmailChangeResult> RequestAsync(UserId userId, string newEmail, string currentPassword, string linkBase,
        CancellationToken cancellationToken);

    Task<EmailChangeResult> ResendAsync(UserId userId, string linkBase, CancellationToken cancellationToken);

    Task CancelAsync(UserId userId, CancellationToken cancellationToken);

    /// <summary>Чи діє ще посилання, і якою мовою показувати сторінку.</summary>
    Task<(bool Valid, string Language)> CheckAsync(string token, CancellationToken cancellationToken);

    /// <returns><c>true</c> — пошту змінено.</returns>
    Task<(bool Changed, string Language)> ConfirmAsync(string token, CancellationToken cancellationToken);
}
