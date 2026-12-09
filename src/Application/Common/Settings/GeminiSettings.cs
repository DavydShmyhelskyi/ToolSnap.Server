namespace Application.Common.Settings
{
    public class GeminiSettings
    {
        public const string SectionName = "GeminiSettings";

        public string ApiKey { get; set; } = string.Empty;

        public string Model { get; set; } = "gemini-3.5-flash";
    }
}
