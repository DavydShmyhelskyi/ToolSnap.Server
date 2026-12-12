using Domain.Models.Files;

namespace Domain.Models.PhotoSessions
{
    public class PhotoForDetection
    {
        public PhotoForDetectionId Id { get; }
        // company_id прибрано: компанія виводиться через PhotoSession.CompanyId (3НФ).
        public PhotoSessionId PhotoSessionId { get; }

        // Назва файлу і шлях - у files (original_name звідси прибрано).
        public StoredFileId FileId { get; }
        public DateTime UploadDate { get; }

        /// <summary>Що на знімку (сторона техніки чи панель); <c>null</c> — звичайне фото.</summary>
        public string? Kind { get; set; }

        // navigation properties
        public PhotoSession? PhotoSession { get; }
        public StoredFile? File { get; private set; }

        private PhotoForDetection(
            PhotoForDetectionId id,
            PhotoSessionId photoSessionId,
            StoredFileId fileId,
            DateTime uploadDate)
        {
            Id = id;
            PhotoSessionId = photoSessionId;
            FileId = fileId;
            UploadDate = uploadDate;
        }

        public static PhotoForDetection New(
            PhotoSessionId photoSessionId,
            StoredFileId fileId)
        {
            return new PhotoForDetection(
                PhotoForDetectionId.New(),
                photoSessionId,
                fileId,
                DateTime.UtcNow
            );
        }

        /// <summary>Префікс сховища для фото сесії детекції.</summary>
        public static string StoragePrefix(PhotoSessionId photoSessionId)
            => $"detections/{photoSessionId.Value}";
    }
}
