using Domain.Models.Users;

namespace Api.DTOs
{
    public record UserSessionDto(
        Guid Id,
        string Client,
        string? DeviceName,
        DateTime CreatedAt,
        DateTime LastUsedAt,
        DateTime ExpiresAt,
        bool IsCurrent)
    {
        public static UserSessionDto FromDomain(UserSession session, Guid? currentSessionId) =>
            new(session.Id.Value, session.Client, session.DeviceName, session.CreatedAt,
                session.LastUsedAt, session.ExpiresAt, session.Id.Value == currentSessionId);
    }
}
