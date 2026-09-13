using Domain.Models.Files;
using Domain.Models.Roles;
using Domain.Models.ToolAssignments;

namespace Domain.Models.Users
{
    public class User : ITenantOwned
    {
        public UserId Id { get; }
        public Guid CompanyId { get; set; }
        public string FullName { get; private set; }
        public string Email { get; private set; }
        public bool ConfirmedEmail { get; private set; }
        public RoleId RoleId { get; private set; }
        public bool IsActive { get; private set; }
        public string PasswordHash { get; private set; }
        public DateTime CreatedAt { get; }
        public double? Latitude { get; private set; }
        public double? Longitude { get; private set; }
        public string? RefreshToken { get; private set; }
        public DateTime? RefreshTokenExpiryTime { get; private set; }
        public string? FcmToken { get; private set; }

        /// <summary>Фото профілю (необов'язкове): рядок у files.</summary>
        public StoredFileId? PhotoFileId { get; private set; }

        // navigation properties
        public Role? Role { get; private set; }
        public StoredFile? Photo { get; private set; }
        public IEnumerable<ToolAssignment> ToolAssignments { get; private set; } = new List<ToolAssignment>();

        private User(UserId id, string fullName, string email, bool confirmedEmail, RoleId roleId, string passwordHash, bool isActive, DateTime createdAt, double? latitude,
            double? longitude)
        {
            Id = id;
            FullName = fullName;
            Email = email;
            ConfirmedEmail = confirmedEmail;
            RoleId = roleId;
            PasswordHash = passwordHash;
            IsActive = isActive;
            CreatedAt = createdAt;
            Latitude = latitude;
            Longitude = longitude;
        }

        public static User New(string fullName, string email, RoleId roleId, string password, bool isActive)
        {
            return new User(
                UserId.New(),
                fullName.Trim(),
                email.Trim(),
                false,
                roleId,
                BCrypt.Net.BCrypt.HashPassword(password),
                isActive,
                DateTime.UtcNow,
                null,
                null);
        }
        public void Update(string fullName, string email, RoleId roleId)
        {
            FullName = fullName.Trim();
            Email = email.Trim();
            ConfirmedEmail = false;
            RoleId = roleId;
        }

        public void UpdateLocation(double? longitude, double? latitude)
        {
            Longitude = longitude;
            Latitude = latitude;
        }

        public void ConfirmEmail() => ConfirmedEmail = true;
        public void ChangePassword(string newPassword) {
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
            RevokeRefreshToken();
        }

        public bool VerifyPassword(string password)
            => BCrypt.Net.BCrypt.Verify(password, PasswordHash);


        public void Activate() => IsActive = true;
        public void Deactivate() => IsActive = false;

        public void SetRefreshToken(string refreshToken, DateTime expiryTime)
        {
            RefreshToken = refreshToken;
            RefreshTokenExpiryTime = expiryTime;
        }

        public void SetFcmToken(string? token) => FcmToken = token;

        /// <summary>
        /// Прив'язує нове фото профілю. Навігацію обнуляємо навмисно: сутність
        /// оновлюється у від'єднаному стані, і завантажений StoredFile інакше
        /// потрапив би в граф як Added (спроба вставити наявний рядок).
        /// </summary>
        public void SetPhoto(StoredFileId fileId)
        {
            PhotoFileId = fileId;
            Photo = null;
        }

        public void RemovePhoto()
        {
            PhotoFileId = null;
            Photo = null;
        }

        /// <summary>Префікс сховища для фото профілю.</summary>
        public static string PhotoStoragePrefix(UserId userId) => $"users/{userId.Value}";

        public void RevokeRefreshToken()
        {
            RefreshToken = null;
            RefreshTokenExpiryTime = null;
        }

        public bool IsRefreshTokenValid(string refreshToken)
        {
            return RefreshToken == refreshToken
                   && RefreshTokenExpiryTime.HasValue
                   && RefreshTokenExpiryTime > DateTime.UtcNow;
        }
    }
}