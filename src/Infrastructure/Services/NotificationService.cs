using Application.Common.Interfaces.Services;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Services
{
    public class NotificationService(ILogger<NotificationService> logger) : INotificationService
    {
        // Надсилання через FCM ще не підключене, тому жодне сповіщення не
        // вважається надісланим.
        public Task<bool> SendPushAsync(string? fcmToken, string title, string body, CancellationToken cancellationToken)
        {
            logger.LogDebug(
                "Push notification not sent ({Reason}). Title: {Title}",
                string.IsNullOrEmpty(fcmToken) ? "no FCM token" : "FCM is not configured",
                title);

            return Task.FromResult(false);
        }
    }
}
