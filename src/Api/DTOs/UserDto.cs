using Domain.Models.Users;

namespace Api.DTOs
{
    public record UserDto(
        Guid Id,
        string FullName,
        string? Email,
        bool ConfirmedEmail,
        Guid RoleId,
        bool IsActive,
        DateTime CreatedAt,
        double? Longitude,
        double? Latitude,
        string? Username = null,
        string? Phone = null,
        bool MustChangePassword = false)
    {
        /// <summary>Лише у відповіді на створення працівника.</summary>
        public string? TemporaryPassword { get; init; }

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
                user.Latitude,
                user.Username,
                user.Phone,
                user.MustChangePassword);
    }

    public record CreateUserDto(
        string FullName,
        string Username,
        Guid RoleId,
        string? Email = null,
        string? Phone = null,
        bool IsActive = true);

    public record UpdateUserDto(
        string FullName,
        string? Email = null,
        Guid? RoleId = null,
        string? Username = null,
        string? Phone = null);

    public record TemporaryPasswordDto(string TemporaryPassword);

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
