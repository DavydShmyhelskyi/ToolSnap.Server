using Domain.Models.ToolPhotos;

namespace Domain.Models.PhotoSessions
{
    public class PhotoForDetection : ITenantOwned
    {
        public PhotoForDetectionId Id { get; }
        public Guid CompanyId { get; set; }
        public PhotoSessionId PhotoSessionId { get; }
        public string OriginalName { get; }
        public DateTime UploadDate { get; }

        // navigation properties
        public PhotoSession? PhotoSession { get; }

        private PhotoForDetection(
            PhotoForDetectionId id,
            PhotoSessionId photoSessionId,
            string originalName,
            DateTime uploadDate)
        {
            Id = id;
            PhotoSessionId = photoSessionId;
            OriginalName = originalName;
            UploadDate = uploadDate;
        }

        public static PhotoForDetection New(
            PhotoSessionId photoSessionId,
            string originalName)
        {
            return new PhotoForDetection(
                PhotoForDetectionId.New(),
                photoSessionId,
                originalName,
                DateTime.UtcNow
            );
        }

        public string GetFilePath()
    => Path.Combine(
        "detections",
        PhotoSessionId.Value.ToString(),
        $"{Id.Value}{Path.GetExtension(OriginalName)}");
    }
}
