using Domain.Models.Files;

namespace Application.Common.Interfaces;

/// <summary>Читає фото зі сховища: оригінал або мініатюру для списків і карток.</summary>
public interface IPhotoReader
{
    /// <summary>
    /// Мініатюра — JPEG зі стороною до 480 пікселів. Якщо зробити її не вдалося, повертає оригінал:
    /// клієнт у будь-якому разі отримує фото.
    /// </summary>
    Task<(byte[] Content, string ContentType)> ReadAsync(StoredFile file, bool thumb, CancellationToken cancellationToken);
}
