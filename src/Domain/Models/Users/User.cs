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
        /// <summary>У працівника може не бути email: він входить іменем або телефоном.</summary>
        public string? Email { get; private set; }
        public string? Username { get; private set; }
        public string? Phone { get; private set; }
        /// <summary>Пароль тимчасовий: доки його не змінено, інші дії недоступні.</summary>
        public bool MustChangePassword { get; private set; }
        public bool ConfirmedEmail { get; private set; }
        public RoleId RoleId { get; private set; }
        public bool IsActive { get; private set; }
        public string PasswordHash { get; private set; }
        public DateTime CreatedAt { get; }
        public double? Latitude { get; private set; }
        public double? Longitude { get; private set; }
        /// <summary>Застаріле: токени тепер у <see cref="UserDevice"/>. Колонка лишається до наступної міграції.</summary>
        public string? FcmToken { get; private set; }

        /// <summary>Фото профілю (необов'язкове): рядок у files.</summary>
        public StoredFileId? PhotoFileId { get; private set; }

        /// <summary>Мова інтерфейсу; <c>null</c> — мова компанії.</summary>
        public string? LanguageCode { get; set; }

        /// <summary>Тема (<c>light</c>, <c>dark</c>, <c>system</c>) і акцентний колір — спільні для пристроїв.</summary>
        public string? Theme { get; set; }

        public string? AccentColor { get; set; }

        // navigation properties
        public Role? Role { get; private set; }
        public StoredFile? Photo { get; private set; }
        public IEnumerable<ToolAssignment> ToolAssignments { get; private set; } = new List<ToolAssignment>();

        private User(UserId id, string fullName, string? email, bool confirmedEmail, RoleId roleId, string passwordHash, bool isActive, DateTime createdAt, double? latitude,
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

        public static User New(string fullName, string? email, RoleId roleId, string password, bool isActive)
        {
            return new User(
                UserId.New(),
                fullName.Trim(),
                Trimmed(email),
                false,
                roleId,
                BCrypt.Net.BCrypt.HashPassword(password),
                isActive,
                DateTime.UtcNow,
                null,
                null);
        }
        public void Update(string fullName, string? email, RoleId roleId)
        {
            FullName = fullName.Trim();
            if (!string.Equals(Email, Trimmed(email), StringComparison.OrdinalIgnoreCase))
                ConfirmedEmail = false;
            Email = Trimmed(email);
            // Стара навігація інакше повернула б попередню роль під час збереження.
            if (RoleId != roleId) Role = null;
            RoleId = roleId;
        }

        public void UpdateLocation(double? longitude, double? latitude)
        {
            Longitude = longitude;
            Latitude = latitude;
        }

        public void ConfirmEmail() => ConfirmedEmail = true;

        /// <summary>Нова пошта, підтверджена переходом за посиланням із листа.</summary>
        public void ChangeEmail(string email)
        {
            Email = email.Trim();
            ConfirmedEmail = true;
        }
        /// <summary>Значення вже приведені до вигляду з <see cref="Logins"/>.</summary>
        public void SetLogins(string? username, string? phone)
        {
            Username = username;
            Phone = phone;
        }

        public void ChangePassword(string newPassword)
        {
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
            MustChangePassword = false;
        }

        public void SetTemporaryPassword(string password)
        {
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password);
            MustChangePassword = true;
        }

        private static string? Trimmed(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        public bool VerifyPassword(string password)
            => BCrypt.Net.BCrypt.Verify(password, PasswordHash);


        public void Activate() => IsActive = true;
        public void Deactivate() => IsActive = false;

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
    }
}