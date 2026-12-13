using Domain.Models.PhotoSessions;

namespace Api.DTOs
{
    public record PhotoSessionDto(
        Guid Id,
        double Latitude,
        double Longitude,
        Guid ActionTypeId,
        DateTimeOffset CreatedAt,
        Guid? UserId = null,
        Guid? ToolId = null,
        Guid? VehicleId = null)
    {
        public static PhotoSessionDto FromDomain(PhotoSession photoSession) =>
            new(
                photoSession.Id.Value,
                photoSession.Latitude,
                photoSession.Longitude,
                photoSession.ActionTypeId.Value,
                photoSession.CreatedAt,
                photoSession.UserId);
    }

    public record CreatePhotoSessionDto(
        double Latitude,
        double Longitude,
        Guid ActionTypeId);
}