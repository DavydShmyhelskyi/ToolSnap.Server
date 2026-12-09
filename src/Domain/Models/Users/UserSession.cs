namespace Domain.Models.Users
{
    /// <summary>
    /// Сесія одного пристрою. Сам refresh-токен не зберігається — лише його хеш.
    /// </summary>
    public class UserSession
    {
        public UserSessionId Id { get; private set; }
        public UserId UserId { get; private set; }
        public string Client { get; private set; }
        public string? DeviceName { get; private set; }
        public string TokenHash { get; private set; }

        /// <summary>Попередній токен: приймається ще кілька секунд після заміни.</summary>
        public string? PreviousTokenHash { get; private set; }

        public DateTime CreatedAt { get; private set; }
        public DateTime LastUsedAt { get; private set; }
        public DateTime ExpiresAt { get; private set; }
        public DateTime? RevokedAt { get; private set; }

        private UserSession(UserSessionId id, UserId userId, string client, string? deviceName, string tokenHash,
            DateTime createdAt, DateTime lastUsedAt, DateTime expiresAt)
        {
            Id = id;
            UserId = userId;
            Client = client;
            DeviceName = deviceName;
            TokenHash = tokenHash;
            CreatedAt = createdAt;
            LastUsedAt = lastUsedAt;
            ExpiresAt = expiresAt;
        }

        public static UserSession New(UserId userId, string client, string? deviceName, string tokenHash,
            TimeSpan lifetime)
        {
            var now = DateTime.UtcNow;
            var name = string.IsNullOrWhiteSpace(deviceName) ? null : deviceName.Trim();
            if (name?.Length > 200) name = name[..200];

            return new UserSession(UserSessionId.New(), userId, client, name, tokenHash, now, now, now + lifetime);
        }

        public bool IsActive(DateTime now) => RevokedAt is null && ExpiresAt > now;

        /// <summary>
        /// Чи годиться пред'явлений токен. Попередній приймається недовго: дві
        /// вкладки оновлюють сесію одночасно, або відповідь загубилась у дорозі.
        /// </summary>
        public bool Accepts(string tokenHash, DateTime now, TimeSpan grace) =>
            TokenHash == tokenHash
            || (PreviousTokenHash == tokenHash && LastUsedAt + grace > now);

        /// <param name="lifetime">Продовжити сесію; <c>null</c> — строк не змінюється.</param>
        public void Rotate(string tokenHash, DateTime now, TimeSpan? lifetime)
        {
            PreviousTokenHash = TokenHash;
            TokenHash = tokenHash;
            LastUsedAt = now;
            if (lifetime is { } value) ExpiresAt = now + value;
        }

        public void Revoke(DateTime now) => RevokedAt ??= now;

        /// <summary>
        /// Пристрій вимкнено в панелі: телефон має стерти локальні дані, а не
        /// просто попросити пароль, як після звичайного закінчення сесії.
        /// </summary>
        public bool Disabled { get; private set; }

        public void Disable(DateTime now)
        {
            Disabled = true;
            Revoke(now);
        }
    }
}
