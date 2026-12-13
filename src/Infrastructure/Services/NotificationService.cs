using Application.Common.Interfaces.Services;
using Application.Common.Settings;
using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Services
{
    /// <summary>Надсилає push через Firebase Cloud Messaging на Installation ID пристрою.</summary>
    public class NotificationService(FirebaseSettings settings, ILogger<NotificationService> logger)
        : INotificationService
    {
        private static readonly object Gate = new();
        private static FirebaseMessaging? _messaging;
        private static bool _initialised;

        public async Task<PushOutcome> SendPushAsync(
            string deviceId, PushMessage message, CancellationToken cancellationToken)
        {
            var messaging = Messaging();
            if (messaging is null)
                return PushOutcome.NotConfigured;

            try
            {
                await messaging.SendAsync(new Message
                {
                    // FID, а не реєстраційний токен: firebase_messaging 17 віддає саме його.
                    Fid = deviceId,
                    Notification = new Notification { Title = message.Title, Body = message.Body },
                    // Застосунок за цим відкриває екран і синхронізується.
                    Data = Data(message),
                    Android = new AndroidConfig { Priority = Priority.High }
                }, cancellationToken);
                return PushOutcome.Delivered;
            }
            catch (FirebaseMessagingException ex)
            {
                var invalid = ex.MessagingErrorCode is MessagingErrorCode.Unregistered
                    or MessagingErrorCode.InvalidArgument
                    or MessagingErrorCode.SenderIdMismatch;
                logger.LogWarning("Push не надіслано ({Code}, {Invalid}).", ex.MessagingErrorCode, invalid);
                return invalid ? PushOutcome.InvalidToken : PushOutcome.Retry;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Push не надіслано: збій зв'язку з Firebase.");
                return PushOutcome.Retry;
            }
        }

        private static Dictionary<string, string> Data(PushMessage message)
        {
            var data = new Dictionary<string, string> { ["route"] = message.Route, ["sync"] = "1" };
            // Телефон прибирає своє локальне нагадування про той самий термін.
            if (message.ReminderId is { } id)
                data["reminder"] = id.ToString();
            return data;
        }

        private FirebaseMessaging? Messaging()
        {
            lock (Gate)
            {
                if (_initialised) return _messaging;
                _initialised = true;

                try
                {
                    var path = settings.ServiceAccountPath;
                    var app = FirebaseApp.DefaultInstance ?? FirebaseApp.Create(new AppOptions
                    {
                        Credential = string.IsNullOrWhiteSpace(path)
                            ? GoogleCredential.GetApplicationDefault()
                            : GoogleCredential.FromFile(path)
                    });
                    _messaging = FirebaseMessaging.GetMessaging(app);
                    logger.LogInformation("Firebase Cloud Messaging підключено.");
                }
                catch (Exception ex)
                {
                    // Без ключа сервер працює, а сповіщення чекають у черзі.
                    logger.LogWarning("Firebase не налаштовано ({Reason}): сповіщення чекатимуть у черзі.",
                        ex.GetType().Name);
                }

                return _messaging;
            }
        }
    }
}
