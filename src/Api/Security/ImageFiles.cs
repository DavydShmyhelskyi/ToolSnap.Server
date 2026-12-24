namespace Api.Security;

/// <summary>
/// Перевірка фото без декодування: формат визначаємо за сигнатурою файлу, а не за
/// назвою чи заявленим типом. Фото стискає телефон; сервер робить лише мініатюри.
/// </summary>
public static class ImageFiles
{
    /// <summary>Найбільше фото, яке приймає сервер.</summary>
    public const long MaxBytes = 10 * 1024 * 1024;

    /// <summary>Тип за початком файлу: JPEG, PNG, WebP; інакше <c>null</c>.</summary>
    public static string? DetectType(ReadOnlySpan<byte> head)
    {
        if (head.Length >= 3 && head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF)
            return "image/jpeg";

        ReadOnlySpan<byte> png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        if (head.Length >= 8 && head[..8].SequenceEqual(png))
            return "image/png";

        // RIFF....WEBP
        if (head.Length >= 12
            && head[..4].SequenceEqual("RIFF"u8)
            && head[8..12].SequenceEqual("WEBP"u8))
            return "image/webp";

        return null;
    }

    /// <summary>Тип квитанції за початком файлу: ті самі фото, а також HEIC і PDF; інакше <c>null</c>.</summary>
    public static string? DetectReceiptType(ReadOnlySpan<byte> head)
    {
        if (head.StartsWith("%PDF-"u8))
            return "application/pdf";

        // ....ftyp + марка контейнера
        if (head.Length >= 12
            && head[4..8].SequenceEqual("ftyp"u8)
            && (head[8..11].SequenceEqual("hei"u8)
                || head[8..11].SequenceEqual("hev"u8)
                || head[8..12].SequenceEqual("mif1"u8)
                || head[8..12].SequenceEqual("msf1"u8)))
            return "image/heic";

        return DetectType(head);
    }

    /// <summary>Текст помилки або <c>null</c>, якщо файл прийнятний.</summary>
    public static string? Check(ReadOnlySpan<byte> head, long length)
    {
        if (length == 0) return "Файл порожній.";
        if (length > MaxBytes) return $"Файл більший за {MaxBytes / 1024 / 1024} МБ.";
        return DetectType(head) is null ? "Приймаються лише фото JPEG, PNG або WebP." : null;
    }
}
