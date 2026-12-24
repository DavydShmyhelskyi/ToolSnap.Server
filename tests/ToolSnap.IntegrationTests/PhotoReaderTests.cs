using Infrastructure.BlobStorage;
using SkiaSharp;
using Xunit;

namespace ToolSnap.IntegrationTests;

/// <summary>Мініатюри: розмір, поворот за EXIF і відмова від небезпечних файлів.</summary>
public class PhotoReaderTests
{
    /// <summary>Ліва половина червона, права синя.</summary>
    internal static byte[] Photo(int width, int height, SKEncodedImageFormat format = SKEncodedImageFormat.Jpeg)
    {
        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        surface.Canvas.Clear(SKColors.Blue);
        surface.Canvas.DrawRect(0, 0, width / 2f, height, new SKPaint { Color = SKColors.Red });
        using var image = surface.Snapshot();
        using var data = image.Encode(format, 90);
        return data.ToArray();
    }

    /// <summary>Додає до JPEG позначку EXIF Orientation: телефон повертає не кадр, а лише цю позначку.</summary>
    private static byte[] Oriented(byte[] jpeg, byte orientation) =>
    [
        .. jpeg.AsSpan(0, 2), 0xFF, 0xE1, 0x00, 0x22, .. "Exif\0\0"u8, .. "MM\0*"u8, 0, 0, 0, 8, 0, 1,
        0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, orientation, 0, 0, 0, 0, 0, 0, .. jpeg.AsSpan(2)
    ];

    private static bool IsRed(SKBitmap bitmap, int x, int y) => bitmap.GetPixel(x, y) is { Red: > 150, Blue: < 100 };

    [Theory]
    [InlineData(1600, 1200, 480, 360)]
    [InlineData(900, 1600, 270, 480)]
    [InlineData(5000, 4, 480, 1)]
    public void A_thumbnail_keeps_the_proportions(int width, int height, int thumbWidth, int thumbHeight)
    {
        var original = Photo(width, height);
        using var thumb = SKBitmap.Decode(PhotoReader.Shrink(original));

        Assert.Equal((thumbWidth, thumbHeight), (thumb.Width, thumb.Height));
        Assert.True(IsRed(thumb, 0, thumb.Height / 2));
        Assert.False(IsRed(thumb, thumb.Width - 1, thumb.Height / 2));
    }

    // Де опиниться червона (ліва) половина, коли кадр поставлять правильно.
    [Theory]
    [InlineData(2, "right")]
    [InlineData(3, "right")]
    [InlineData(4, "left")]
    [InlineData(5, "top")]
    [InlineData(6, "top")]
    [InlineData(7, "bottom")]
    [InlineData(8, "bottom")]
    public void A_photo_taken_sideways_is_turned(byte orientation, string red)
    {
        using var thumb = SKBitmap.Decode(PhotoReader.Shrink(Oriented(Photo(1600, 1200), orientation)));

        Assert.Equal(orientation >= 5 ? (360, 480) : (480, 360), (thumb.Width, thumb.Height));
        var (x, y) = (thumb.Width / 2, thumb.Height / 2);
        Assert.Equal(red == "left", IsRed(thumb, 5, y) && !IsRed(thumb, thumb.Width - 5, y));
        Assert.Equal(red == "right", !IsRed(thumb, 5, y) && IsRed(thumb, thumb.Width - 5, y));
        Assert.Equal(red == "top", IsRed(thumb, x, 5) && !IsRed(thumb, x, thumb.Height - 5));
        Assert.Equal(red == "bottom", !IsRed(thumb, x, 5) && IsRed(thumb, x, thumb.Height - 5));
    }

    [Fact]
    public void Small_broken_and_huge_photos_are_left_as_they_are()
    {
        // PNG на 40 мільйонів пікселів важить кілобайти, а в пам'яті був би 160 МБ.
        var bomb = Photo(8000, 5000, SKEncodedImageFormat.Png);

        Assert.True(bomb.Length < 500_000);
        Assert.Null(PhotoReader.Shrink(bomb));
        Assert.Null(PhotoReader.Shrink(Photo(200, 100)));
        Assert.Null(PhotoReader.Shrink("не фото"u8.ToArray()));
        Assert.Null(PhotoReader.Shrink([]));
    }
}
