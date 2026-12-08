using Api.Services.GemeniAiService;
using Api.Services.GemeniAiService.Models;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Tiff;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace ToolSnap.IntegrationTests;

public class DetectionImageOptimizerTests
{
    private static ImageContent Picture(IImageEncoder encoder, string mimeType)
    {
        using var image = new Image<Rgb24>(1600, 1200);
        using var stream = new MemoryStream();
        image.Save(stream, encoder);
        return new ImageContent { Content = stream.ToArray(), MimeType = mimeType, FileName = "p" };
    }

    [Fact]
    public void A_photo_is_downscaled()
    {
        var original = Picture(new JpegEncoder { Quality = 95 }, "image/jpeg");

        var result = DetectionImageOptimizer.Optimize(original, 800, 75);

        using var decoded = Image.Load(result.Content);
        Assert.Equal(800, decoded.Width);
    }

    [Fact]
    public void A_tiff_is_never_decoded()
    {
        var original = Picture(new TiffEncoder(), "image/jpeg");

        var result = DetectionImageOptimizer.Optimize(original, 800, 75);

        Assert.Same(original, result);
    }
}
