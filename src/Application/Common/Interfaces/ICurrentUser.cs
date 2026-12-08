using Domain.Models.Users;

namespace Application.Common.Interfaces
{
    /// <summary>Хто виконує запит. Лише з JWT, ніколи з тіла чи адреси запиту.</summary>
    public interface ICurrentUser
    {
        UserId? Id { get; }
        string? Role { get; }
        UserSessionId? SessionId { get; }
    }
}
