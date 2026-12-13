namespace Domain.Models.Users;

/// <summary>
/// Запит на зміну пошти, що чекає переходу за посиланням із листа. Сам токен не
/// зберігається — лише його хеш; нова адреса лежить зашифрованою.
/// </summary>
public class EmailChangeRequest
{
    public Guid Id { get; private set; }
    public UserId UserId { get; private set; }
    public string NewEmail { get; private set; }
    public string TokenHash { get; private set; }

    /// <summary>
    /// Відбиток пароля й чинної пошти на мить запиту: після зміни будь-чого з них
    /// посилання більше не діє.
    /// </summary>
    public string Stamp { get; private set; }

    public DateTime CreatedAt { get; private set; }
    public DateTime ExpiresAt { get; private set; }

    /// <summary>Коли запит закрито: підтверджено, скасовано чи замінено новішим.</summary>
    public DateTime? ClosedAt { get; private set; }

    private EmailChangeRequest(Guid id, UserId userId, string newEmail, string tokenHash, string stamp,
        DateTime createdAt, DateTime expiresAt)
    {
        Id = id;
        UserId = userId;
        NewEmail = newEmail;
        TokenHash = tokenHash;
        Stamp = stamp;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
    }

    public static EmailChangeRequest New(UserId userId, string newEmail, string tokenHash, string stamp,
        DateTime now, TimeSpan lifetime) =>
        new(Guid.NewGuid(), userId, newEmail, tokenHash, stamp, now, now + lifetime);

    public bool IsPending(DateTime now) => ClosedAt is null && ExpiresAt > now;

    public void Close(DateTime now) => ClosedAt ??= now;
}
