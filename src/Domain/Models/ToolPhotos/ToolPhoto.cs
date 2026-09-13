using Domain.Models.Files;
using Domain.Models.Tools;

namespace Domain.Models.ToolPhotos
{
    public class ToolPhoto
    {
        public ToolPhotoId Id { get; }
        // company_id прибрано: компанія виводиться через Tool.CompanyId (3НФ).

        // Назва файлу і шлях у сховищі живуть у files (original_name звідси
        // прибрано - це був дубль).
        public StoredFileId FileId { get; }
        public ToolId ToolId { get; }
        public DateTime UploadDate { get; }
        public PhotoTypeId PhotoTypeId { get; }

        // navigation properties
        public PhotoType? PhotoType { get; private set; }
        public Tool? Tool { get; private set; }
        public StoredFile? File { get; private set; }

        private ToolPhoto(
            ToolPhotoId id,
            StoredFileId fileId,
            ToolId toolId,
            PhotoTypeId photoTypeId,
            DateTime uploadDate)
        {
            Id = id;
            FileId = fileId;
            ToolId = toolId;
            PhotoTypeId = photoTypeId;
            UploadDate = uploadDate;
        }

        public static ToolPhoto New(
            ToolId toolId,
            PhotoTypeId photoTypeId,
            StoredFileId fileId)
        {
            return new ToolPhoto(
                ToolPhotoId.New(),
                fileId,
                toolId,
                photoTypeId,
                DateTime.UtcNow
            );
        }

        /// <summary>Префікс сховища для фото інструмента.</summary>
        public static string StoragePrefix(ToolId toolId) => $"tools/{toolId.Value}";
    }
}
