namespace Api.DTOs;

/// <param name="Client"><c>mobile</c> (типово) або <c>admin</c>: для панелі токен оновлення
/// передається лише в httpOnly cookie.</param>
public record LoginDto(
    string? Email,
    string Password,
    string? Client = null,
    string? DeviceName = null,
    string? Login = null)
{
    /// <summary>Email, телефон або ім'я; старі клієнти надсилають значення в <c>email</c>.</summary>
    public string Identifier() => (string.IsNullOrWhiteSpace(Login) ? Email : Login)?.Trim() ?? string.Empty;
}

public record RegisterDto(
    string FullName,
    string Email,
    string Password,
    string? CompanyName = null);

/// <summary>Телефон передає токен тут, адмін-панель — у cookie.</summary>
public record RefreshTokenDto(
    string? RefreshToken = null);

public record AuthenticationResponseDto(
    Guid Id,
    string FullName,
    string? Email,
    string Role,
    bool IsActive,
    bool EmailConfirmed,
    string AccessToken,
    string? RefreshToken,
    Guid CompanyId,
    bool MustChangePassword = false,
    string? Username = null,
    string? Phone = null);
