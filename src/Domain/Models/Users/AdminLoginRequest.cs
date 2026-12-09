using System.Security.Cryptography;
using System.Text;

namespace Domain.Models.Users;

public static class AdminLoginStatuses
{
    public const string Pending = "pending";
    public const string Approved = "approved";
    public const string Denied = "denied";
    public const string Consumed = "consumed";
}

/// <summary>
/// Запит на вхід у панель, який підтверджують у телефоні. Код бачить користувач і вводить
/// у застосунку; токен отримає лише той браузер, що знає окремий секрет (не код).
/// </summary>
public class AdminLoginRequest
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(2);
    public const int MaxSecretAttempts = 5;

    public Guid Id { get; private set; }
    public string CodeHash { get; private set; }
    public string SecretHash { get; private set; }

    /// <summary>«Chrome · Windows» — щоб власник бачив, звідки просять вхід.</summary>
    public string Browser { get; private set; }

    public DateTime RequestedAt { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    public string Status { get; private set; }
    public UserId? ApprovedBy { get; private set; }
    public DateTime? DecidedAt { get; private set; }

    /// <summary>Невдалі спроби забрати токен із хибним секретом.</summary>
    public int Attempts { get; private set; }

    private AdminLoginRequest(Guid id, string codeHash, string secretHash, string browser,
        DateTime requestedAt, DateTime expiresAt, string status)
    {
        Id = id;
        CodeHash = codeHash;
        SecretHash = secretHash;
        Browser = browser;
        RequestedAt = requestedAt;
        ExpiresAt = expiresAt;
        Status = status;
    }

    public static AdminLoginRequest New(string codeHash, string secretHash, string browser)
    {
        var now = DateTime.UtcNow;
        return new AdminLoginRequest(Guid.NewGuid(), codeHash, secretHash,
            browser.Length > 120 ? browser[..120] : browser, now, now + Lifetime, AdminLoginStatuses.Pending);
    }

    public bool IsExpired(DateTime now) => now > ExpiresAt || Attempts >= MaxSecretAttempts;

    public void Approve(UserId userId, DateTime now)
    {
        Status = AdminLoginStatuses.Approved;
        ApprovedBy = userId;
        DecidedAt = now;
    }

    public void Deny(UserId userId, DateTime now)
    {
        Status = AdminLoginStatuses.Denied;
        ApprovedBy = userId;
        DecidedAt = now;
    }

    /// <summary>Секрет перевіряється за сталий час; помилки лічаться.</summary>
    public bool CheckSecret(string secretHash)
    {
        var matches = CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(SecretHash), Encoding.ASCII.GetBytes(secretHash));
        if (!matches) Attempts++;
        return matches;
    }

    /// <summary>Токен видається лише раз.</summary>
    public void Consume() => Status = AdminLoginStatuses.Consumed;
}
