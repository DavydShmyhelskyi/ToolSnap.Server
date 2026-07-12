namespace Api.DTOs;

public record LoginDto(
    string Email,
    string Password);

public record RegisterDto(
    string FullName,
    string Email,
    string Password,
    Guid? RoleId = null,
    string? CompanyName = null);

public record RefreshTokenDto(
    string RefreshToken);

public record AuthenticationResponseDto(
    Guid Id,
    string FullName,
    string Email,
    string Role,
    bool IsActive,
    bool EmailConfirmed,
    string AccessToken,
    string RefreshToken,
    Guid CompanyId);