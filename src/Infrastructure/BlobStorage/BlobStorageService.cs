using Application.Common.Interfaces;
using Application.Common.Settings;
using LanguageExt;

namespace Infrastructure.BlobStorage;

public class LocalFileStorage(FileStorageSettings settings) : IFileStorage
{
    private readonly string _rootPath = string.IsNullOrWhiteSpace(settings.Root) ? "uploads" : settings.Root;

    private List<string>? _tracked;

    public IUploads Track() => new Uploads(this);

    private sealed class Uploads : IUploads
    {
        private readonly LocalFileStorage _storage;
        private readonly List<string> _files = [];

        public Uploads(LocalFileStorage storage) => (_storage, storage._tracked) = (storage, _files);

        public void Keep() => _files.Clear();

        public async ValueTask DisposeAsync()
        {
            _storage._tracked = null;
            foreach (var file in _files)
                await _storage.DeleteAsync(file, CancellationToken.None);
        }
    }

    public async Task<Unit> UploadAsync(Stream stream, string fileFullPath, CancellationToken cancellationToken)
    {
        var fullPath = Path.Combine(_rootPath, fileFullPath);

        var directory = Path.GetDirectoryName(fullPath);
        if (!Directory.Exists(directory))
            Directory.CreateDirectory(directory!);

        _tracked?.Add(fileFullPath);
        // Спершу поруч, потім перейменування: недописаний файл ніхто не прочитає, навіть якщо процес обірветься.
        var partial = $"{fullPath}.{Guid.NewGuid():N}.partial";
        try
        {
            await using (var fileStream = new FileStream(partial, FileMode.CreateNew))
                await stream.CopyToAsync(fileStream, cancellationToken);
            File.Move(partial, fullPath, overwrite: true);
        }
        catch
        {
            File.Delete(partial);
            throw;
        }

        return Unit.Default;
    }

    public Task<Unit> DeleteAsync(string fileFullPath, CancellationToken cancellationToken)
    {
        var fullPath = Path.Combine(_rootPath, fileFullPath);

        if (File.Exists(fullPath))
            File.Delete(fullPath);

        // Мініатюра не має пережити своє фото.
        var thumb = Path.Combine(_rootPath, PhotoReader.ThumbKey(fileFullPath));
        if (File.Exists(thumb))
            File.Delete(thumb);

        return Task.FromResult(Unit.Default);
    }
    public async Task<byte[]> ReadAsync(string fileFullPath, CancellationToken cancellationToken)
    {
        var fullPath = Path.Combine(_rootPath, fileFullPath);

        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"File not found: {fileFullPath}");

        await using var fileStream = new FileStream(fullPath, FileMode.Open, FileAccess.Read);
        using var memoryStream = new MemoryStream();

        await fileStream.CopyToAsync(memoryStream, cancellationToken);
        return memoryStream.ToArray();
    }
}
