using Api.Services.GemeniAiService.Models;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

namespace Api.Services.GemeniAiService
{
    public static class DetectionImageOptimizer
    {
        // Лише формати фото з телефону. TIFF та решту декодерів вимкнено: саме
        // в них відомі вразливості ImageSharp 3.1.12.
        private static readonly DecoderOptions PhotoFormatsOnly = new()
        {
            // Метадані (зокрема ICC-профіль) для розпізнавання не потрібні.
            SkipMetadata = true,
            Configuration = new Configuration(
                new JpegConfigurationModule(),
                new PngConfigurationModule(),
                new WebpConfigurationModule())
        };

        // Downscales and re-encodes an image so it is cheap to send to Gemini.
        // Falls back to the original bytes if the image cannot be decoded or if
        // re-encoding does not make it smaller (e.g. already small and well compressed).
        public static ImageContent Optimize(ImageContent image, int maxDimension, int jpegQuality)
        {
            try
            {
                using var loaded = Image.Load(PhotoFormatsOnly, image.Content);

                var largestSide = Math.Max(loaded.Width, loaded.Height);
                if (largestSide > maxDimension)
                {
                    // Size(maxDimension, maxDimension) + ResizeMode.Max keeps aspect ratio.
                    loaded.Mutate(x => x.Resize(new ResizeOptions
                    {
                        Mode = ResizeMode.Max,
                        Size = new Size(maxDimension, maxDimension)
                    }));
                }

                using var output = new MemoryStream();
                loaded.Save(output, new JpegEncoder { Quality = jpegQuality });

                if (output.Length >= image.Content.Length)
                    return image;

                return new ImageContent
                {
                    Content = output.ToArray(),
                    MimeType = "image/jpeg",
                    FileName = image.FileName
                };
            }
            catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException)
            {
                return image;
            }
        }
    }
}
