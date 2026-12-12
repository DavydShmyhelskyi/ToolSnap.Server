using System.Security.Claims;
using Api.Security;
using Application.Common.Evidence;

namespace Api.DTOs;

/// <summary>Докази дії з клієнта; усі поля необов'язкові.</summary>
public record EvidenceDto(
    Guid? PhotoSessionId = null,
    double? Latitude = null,
    double? Longitude = null,
    bool IsMocked = false,
    DateTime? ClientAt = null,
    bool Manual = false,
    bool LowQuality = false,
    decimal? Usage = null);

public static class EvidenceMapping
{
    /// <summary>
    /// Прямий маршрут: власник чи адміністратор оформлює з панелі й може без фото
    /// (дія отримує позначку), працівник — лише з фото.
    /// </summary>
    public static ActionEvidenceInput ToInput(this EvidenceDto? dto, ClaimsPrincipal user) => new()
    {
        ActorId = user.GetUserId() ?? Guid.Empty,
        AllowWithoutPhoto = user.IsPrivileged(),
        PhotoSessionId = dto?.PhotoSessionId,
        Latitude = dto?.Latitude,
        Longitude = dto?.Longitude,
        Mocked = dto?.IsMocked ?? false,
        ClientAt = dto?.ClientAt,
        Manual = dto?.Manual ?? false,
        LowQuality = dto?.LowQuality ?? false,
        Usage = dto?.Usage
    };
}
