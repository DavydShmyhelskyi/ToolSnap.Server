using Domain.Models.Users;

namespace Api.DTOs
{
    public record UserDto(
        Guid Id,
        string FullName,
        string Email,
        bool ConfirmedEmail,
        Guid RoleId,
        bool IsActive,
        DateTime CreatedAt,
        double? Longitude,
        double? Latitude)
    {
        public static UserDto FromDomain(User user) =>
            new(
                user.Id.Value,
                user.FullName,
                user.Email,
                user.ConfirmedEmail,
                user.RoleId.Value,
                user.IsActive,
                user.CreatedAt,
                user.Longitude,
                user.Latitude);
    }

    public record CreateUserDto(
        string FullName,
        string Email,
        Guid RoleId,
        string Password,
        bool IsActive = true);

    public record UpdateUserDto(
        string FullName,
        string Email,
        Guid? RoleId = null);

    public record ChangePasswordDto(
        string CurrentPassword,
        string NewPassword);

    public record SetUserFcmTokenDto(string? FcmToken);

    /// <summary>Фото профілю надсилається multipart-ом.</summary>
    public class UploadUserPhotoDto
    {
        public IFormFile File { get; set; } = default!;
    }
}
