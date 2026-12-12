using Domain.Models.PhotoSessions;

namespace Api.DTOs
{
    public record PhotoForDetectionDto(
        Guid Id,
        Guid PhotoSessionId,
        string OriginalName,
        DateTimeOffset UploadDate,
        Guid FileId)
    {
        // Назва файлу - з files (Include(x => x.File) у PhotoForDetectionQueries).
        public static PhotoForDetectionDto FromDomain(PhotoForDetection photoForDetection) =>
            new(
                photoForDetection.Id.Value,
                photoForDetection.PhotoSessionId.Value,
                photoForDetection.File?.OriginalName ?? string.Empty,
                photoForDetection.UploadDate,
                photoForDetection.FileId.Value);
    }

    public record CreatePhotoForDetectionDto(
    Guid PhotoSessionId,
    IFormFile File,
    string? Kind = null);
}