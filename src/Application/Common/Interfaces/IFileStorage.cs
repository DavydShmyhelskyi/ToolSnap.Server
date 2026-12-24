using LanguageExt;

namespace Application.Common.Interfaces;

public interface IFileStorage
{
    Task<Unit> UploadAsync(Stream stream, string fileFullPath, CancellationToken cancellationToken);
    Task<Unit> DeleteAsync(string fileFullPath, CancellationToken cancellationToken);
    Task<byte[]> ReadAsync(string fileFullPath, CancellationToken cancellationToken);

    /// <summary>Відтепер запам'ятовує записані файли, щоб прибрати їх, якщо саму дію не збережено.</summary>
    IUploads Track();
}

/// <summary>Файли однієї дії: без <see cref="Keep"/> під час звільнення видаляються.</summary>
public interface IUploads : IAsyncDisposable
{
    void Keep();
}