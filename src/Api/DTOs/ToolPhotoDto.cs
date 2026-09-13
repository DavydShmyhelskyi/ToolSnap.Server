using Domain.Models.ToolPhotos;

namespace Api.DTOs
{
    public record ToolPhotoDto(
        Guid Id,
        string OriginalName,
        Guid ToolId,
        DateTime UploadDate,
        Guid FileId)
    {
        // Назва файлу - з files (Include(x => x.File) у ToolPhotosQueries).
        public static ToolPhotoDto FromDomain(ToolPhoto toolPhoto) =>
            new(
                toolPhoto.Id.Value,
                toolPhoto.File?.OriginalName ?? string.Empty,
                toolPhoto.ToolId.Value,
                toolPhoto.UploadDate,
                toolPhoto.FileId.Value);
    }

    public class CreateToolPhotoDto
    {
        public Guid ToolId { get; set; }
        public Guid PhotoTypeId { get; set; }
        public IFormFile File { get; set; } = default!;
    }

    public record ToolPhotoFileDto(
        string FileName,
        byte[] Content 
    );
}