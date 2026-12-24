using Application.Common.Interfaces;
using Application.Common.Interfaces.Repositories;
using Domain.Models.Files;
using Domain.Models.Sync;

namespace Application.Entities.Sync;

public static class SyncFiles
{
    /// <summary>Скільки фото непринятих дій одного працівника зберігаємо.</summary>
    public const int MaxPerUser = 200;

    /// <summary>Фото непринятої дії лишається, щоб адміністратор бачив, що сталося.</summary>
    public static async Task AttachAsync(
        SyncAction record,
        PhoneAction action,
        IStoredFileRepository fileRepository,
        IFileStorage fileStorage,
        CancellationToken cancellationToken)
    {
        if (action.Files.FirstOrDefault() is not { } source)
            return;

        var file = StoredFile.New($"sync-problems/{record.Id}", string.IsNullOrWhiteSpace(source.Name) ? "file" : source.Name,
            source.ContentType, source.Content.Length);
        await fileRepository.AddAsync(file, cancellationToken);
        using var stream = new MemoryStream(source.Content);
        await fileStorage.UploadAsync(stream, file.StorageKey, cancellationToken);
        record.AttachFile(file.Id);
    }
}
