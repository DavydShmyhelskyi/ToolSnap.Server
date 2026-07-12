namespace Application.Common.Settings
{
    public class GeminiSettings
    {
        public const string SectionName = "GeminiSettings";

        public string ApiKey { get; set; } = string.Empty;

        public string Model { get; set; } = "gemini-3.5-flash";

        // Images are downscaled so max(width, height) <= MaxImageDimension before
        // being base64-encoded into the Gemini request. Gemini tiles images at 768px,
        // so anything much larger than ~1024px adds cost without adding accuracy.
        public int MaxImageDimension { get; set; } = 1024;

        // JPEG re-encode quality (1-100) for detection images.
        public int ImageJpegQuality { get; set; } = 75;
    }
}
