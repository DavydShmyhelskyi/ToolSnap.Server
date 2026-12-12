using Domain.Models.DetectedTools;
using Domain.Models.Locations;

namespace Domain.Models.PhotoSessions
{
    public class PhotoSession : ITenantOwned
    {
        public PhotoSessionId Id { get; init; }
        public Guid CompanyId { get; set; }
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public ActionTypeId ActionTypeId { get; set; }
        public DateTime CreatedAt { get; set; }

        /// <summary>Хто зробив знімки; <c>null</c> — сесії, створені до появи поля.</summary>
        public Guid? UserId { get; set; }

        /// <summary>Коли фото стали доказом дії: вдруге їх не приймають.</summary>
        public DateTime? UsedAt { get; set; }

        // navigation properties
        public IEnumerable<PhotoForDetection> PhotosForDetection { get; private set; } = new List<PhotoForDetection>();
        public ActionType? ActionType { get; private set; }
        public IEnumerable<DetectedTool> DetectedTools { get; private set; } = new List<DetectedTool>();

        private PhotoSession(
              PhotoSessionId id,
              double latitude,
              double longitude,
              ActionTypeId actionTypeId,
              DateTime createdAt)
        {
            Id = id;
            Latitude = latitude;
            Longitude = longitude;
            ActionTypeId = actionTypeId;
            CreatedAt = createdAt;
        }


        public static PhotoSession New(double latitude, double longitude, ActionTypeId actionTypeId)
        {
            return new PhotoSession(PhotoSessionId.New(), latitude, longitude, actionTypeId, DateTime.UtcNow);
        }
    }
}
