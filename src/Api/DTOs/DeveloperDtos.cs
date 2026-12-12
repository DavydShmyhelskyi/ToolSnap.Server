using Domain.Models.Developer;

namespace Api.DTOs;

public record DeveloperSectionDto(string Key, string Group, bool CanView, bool CanEdit, bool Sensitive);

public record DeveloperGrantDto(
    Guid Id, string State, IReadOnlyDictionary<string, string> Permissions, DateTime CreatedAt,
    DateTime? ExpiresAt, int DurationHours, string? DeveloperName);

public record DeveloperAuditDto(DateTime At, string Method, string Path, int Status, string? DeveloperName);

public record DeveloperAccessDto(IReadOnlyList<DeveloperGrantDto> Grants, IReadOnlyList<DeveloperAuditDto> Journal);

public record CreateDeveloperGrantDto(IReadOnlyDictionary<string, string> Permissions, int DurationHours);

public record CreatedDeveloperGrantDto(Guid Id, string Code, DateTime CodeExpiresAt);

public record RedeemDeveloperCodeDto(string Code);

public record DeveloperCompanyDto(
    Guid CompanyId, string Name, IReadOnlyDictionary<string, string> Permissions, DateTime ExpiresAt);

public class CreateDeveloperRequestDto
{
    public string Type { get; set; } = "";
    public string Text { get; set; } = "";
    public IFormFile? File { get; set; }
}

public record DeveloperRequestDto(
    Guid Id, string Type, string Text, string Status, DateTime CreatedAt, DateTime UpdatedAt, bool HasFile,
    string? CompanyName, string? AuthorName)
{
    public static DeveloperRequestDto FromDomain(DeveloperRequest r, string? company, string? author) =>
        new(r.Id, r.Type, r.Text, r.Status, r.CreatedAt, r.UpdatedAt, r.FileId is not null, company, author);
}

public record SetDeveloperRequestStatusDto(string Status);
