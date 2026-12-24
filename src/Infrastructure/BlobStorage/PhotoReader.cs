using Application.Common.Interfaces;
using Domain.Models.Files;
using Microsoft.Extensions.Logging;
using SkiaSharp;

namespace Infrastructure.BlobStorage;

/// <summary>
/// Мініатюра створюється під час першого запиту й лишається у сховищі поруч з оригіналами (<see cref="ThumbKey"/>).
/// </summary>
public class PhotoReader(IFileStorage storage, ILogger<PhotoReader> logger) : IPhotoReader
{
    private const int Side = 400;

    /// <summary>Стільки пікселів дозволено розгорнути в пам'яті (4 байти на піксель). Малий файл може описувати величезне зображення.</summary>
    private const long MaxPixels = 25_000_000;

    /// <summary>Деякі формати розгортаються лише повністю, навіть коли просять зменшене. Камери телефонів — до 50 мільйонів.</summary>
    private const long MaxSourcePixels = 50_000_000;

    // Декодування займає процесор і пам'ять, тому одночасних — небагато, хоч би скільки списків відкрили.
    private static readonly SemaphoreSlim Decoders = new(2);

    public static string ThumbKey(string storageKey) => $"thumbs/{storageKey}.jpg";

    public async Task<(byte[] Content, string ContentType)> ReadAsync(
        StoredFile file, bool thumb, CancellationToken cancellationToken)
    {
        if (thumb && await ThumbAsync(file.StorageKey, cancellationToken) is { } small)
            return (small, "image/jpeg");

        return (await storage.ReadAsync(file.StorageKey, cancellationToken), file.ContentType);
    }

    private async Task<byte[]?> ThumbAsync(string storageKey, CancellationToken cancellationToken)
    {
        var key = ThumbKey(storageKey);
        try
        {
            return await storage.ReadAsync(key, cancellationToken);
        }
        catch (FileNotFoundException)
        {
            // Ще не робили.
        }

        var original = await storage.ReadAsync(storageKey, cancellationToken);
        byte[]? small;
        await Decoders.WaitAsync(cancellationToken);
        try
        {
            small = Shrink(original);
        }
        finally
        {
            Decoders.Release();
        }

        if (small is null) return null;

        try
        {
            await storage.UploadAsync(new MemoryStream(small), key, cancellationToken);
        }
        catch (IOException error)
        {
            // Диск повний чи недоступний: мініатюру все одно віддаємо, збережемо наступного разу.
            logger.LogWarning(error, "Thumbnail was not saved");
        }

        return small;
    }

    /// <summary>Зменшене фото або <c>null</c>, якщо це не зображення, воно завелике чи й так мале.</summary>
    public static byte[]? Shrink(byte[] original)
    {
        using var data = SKData.CreateCopy(original);
        using var codec = SKCodec.Create(data);
        if (codec is null || (long)codec.Info.Width * codec.Info.Height > MaxSourcePixels) return null;

        var scale = (float)Side / Math.Max(codec.Info.Width, codec.Info.Height);
        if (scale >= 1) return null;

        // JPEG уміє розгортатися одразу зменшеним, PNG — ні, і тоді це повний розмір.
        var size = codec.GetScaledDimensions(scale);
        if ((long)size.Width * size.Height > MaxPixels) return null;

        using var decoded = new SKBitmap(new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
        if (codec.GetPixels(decoded.Info, decoded.GetPixels()) is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
            return null;

        // Телефон часто зберігає кадр боком і лише позначає поворот; у мініатюрі цієї позначки вже не буде.
        var turned = codec.EncodedOrigin >= SKEncodedOrigin.LeftTop;
        var width = Math.Max(1, (int)Math.Round(codec.Info.Width * scale));
        var height = Math.Max(1, (int)Math.Round(codec.Info.Height * scale));
        using var surface = SKSurface.Create(new SKImageInfo(turned ? height : width, turned ? width : height));
        surface.Canvas.Clear(SKColors.White);
        surface.Canvas.Concat(Upright(codec.EncodedOrigin, width, height));
        using var image = SKImage.FromBitmap(decoded);
        surface.Canvas.DrawImage(image, SKRect.Create(width, height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));

        using var result = surface.Snapshot();
        using var encoded = result.Encode(SKEncodedImageFormat.Jpeg, 72);
        return encoded.ToArray();
    }

    /// <summary>Матриця, що ставить кадр правильно за позначкою EXIF.</summary>
    private static SKMatrix Upright(SKEncodedOrigin origin, float w, float h) => origin switch
    {
        SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
        _ => SKMatrix.Identity
    };
}
