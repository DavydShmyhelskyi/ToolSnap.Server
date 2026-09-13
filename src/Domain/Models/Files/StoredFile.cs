namespace Domain.Models.Files
{
    /// <summary>
    /// Метадані завантаженого файлу (таблиця files). Єдине місце, де живуть
    /// оригінальна назва і шлях у сховищі: раніше original_name дублювався в
    /// tool_photos і photos_for_detection, а шлях щоразу збирався в коді.
    /// </summary>
    public class StoredFile
    {
        public StoredFileId Id { get; }

        /// <summary>Ключ у сховищі, напр. "tools/{toolId}/{fileId}.jpg".</summary>
        public string StorageKey { get; }
        public string OriginalName { get; }
        public string ContentType { get; }
        public long SizeBytes { get; }
        public DateTime CreatedAt { get; }

        private StoredFile(
            StoredFileId id,
            string storageKey,
            string originalName,
            string contentType,
            long sizeBytes,
            DateTime createdAt)
        {
            Id = id;
            StorageKey = storageKey;
            OriginalName = originalName;
            ContentType = contentType;
            SizeBytes = sizeBytes;
            CreatedAt = createdAt;
        }

        /// <summary>
        /// Створює метадані й одразу фіксує шлях: {prefix}/{id}{розширення}.
        /// Шлях зберігається, а не виводиться, тому старі файли лишаються
        /// доступними за своїми історичними ключами.
        /// </summary>
        public static StoredFile New(
            string prefix,
            string originalName,
            string? contentType,
            long sizeBytes)
        {
            if (string.IsNullOrWhiteSpace(originalName))
                throw new ArgumentException("OriginalName is required.", nameof(originalName));

            var id = StoredFileId.New();
            var extension = Path.GetExtension(originalName);

            return new StoredFile(
                id,
                $"{prefix.TrimEnd('/')}/{id.Value}{extension}",
                originalName,
                string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType,
                sizeBytes,
                DateTime.UtcNow);
        }
    }
}
