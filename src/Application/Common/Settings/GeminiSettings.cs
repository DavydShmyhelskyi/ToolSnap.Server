namespace Application.Common.Settings
{
    public class GeminiSettings
    {
        public const string SectionName = "GeminiSettings";

        public string ApiKey { get; set; } = string.Empty;

        public string Model { get; set; } = "gemini-3.5-flash";

        /// <summary>
        /// Таймаут одного запиту до Gemini, с (10–600). Обрив — тимчасова помилка: черга повторить
        /// завдання. Оренду на цей час тримає heartbeat обробника.
        /// </summary>
        public int TimeoutSeconds { get; set; } = 120;
    }
}
