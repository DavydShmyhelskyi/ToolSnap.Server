namespace Domain.Models.Users
{
    /// <summary>
    /// Пристрій користувача для push: один рядок на сесію телефона. Ідентифікатор
    /// Firebase лежить зашифрованим; пристрій діє, поки діє його сесія.
    /// </summary>
    public class UserDevice
    {
        public Guid Id { get; private set; }
        public UserId UserId { get; private set; }
        public UserSessionId? SessionId { get; private set; }
        public string FcmToken { get; private set; }
        public DateTime UpdatedAt { get; private set; }

        private UserDevice(Guid id, UserId userId, UserSessionId? sessionId, string fcmToken, DateTime updatedAt)
        {
            Id = id;
            UserId = userId;
            SessionId = sessionId;
            FcmToken = fcmToken;
            UpdatedAt = updatedAt;
        }

        public static UserDevice New(UserId userId, UserSessionId? sessionId, string fcmToken) =>
            new(Guid.NewGuid(), userId, sessionId, fcmToken, DateTime.UtcNow);

        public void Update(UserId userId, UserSessionId? sessionId, string fcmToken)
        {
            UserId = userId;
            SessionId = sessionId;
            FcmToken = fcmToken;
            UpdatedAt = DateTime.UtcNow;
        }
    }
}
