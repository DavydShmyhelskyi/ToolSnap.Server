namespace Application.Common.Interfaces.Services
{
    /// <param name="Route">Екран застосунку, який відкрити при натисканні.</param>
    /// <param name="ReminderId">Видача, про термін якої нагадуємо.</param>
    public record PushMessage(string Title, string Body, string Route, Guid? ReminderId = null);

    public enum PushOutcome
    {
        Delivered,

        /// <summary>Тимчасова помилка (мережа, ліміти): спробувати пізніше.</summary>
        Retry,

        /// <summary>Пристрій більше не існує або ідентифікатор не той: його треба забути.</summary>
        InvalidToken,

        /// <summary>Firebase на сервері не налаштовано.</summary>
        NotConfigured
    }

    public interface INotificationService
    {
        /// <param name="deviceId">Firebase Installation ID пристрою (FID).</param>
        Task<PushOutcome> SendPushAsync(string deviceId, PushMessage message, CancellationToken cancellationToken);
    }
}
