namespace Application.Common.Interfaces.Services
{
    public interface INotificationService
    {
        /// <summary><c>true</c> — сповіщення справді передано на доставку.</summary>
        Task<bool> SendPushAsync(string? fcmToken, string title, string body, CancellationToken cancellationToken);
    }
}
