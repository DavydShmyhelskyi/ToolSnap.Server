namespace Domain.Models.Damage;

/// <summary>
/// Порівняння фото «до» і «після», яке зробив ШІ на прохання адміністратора. Лише підказка:
/// ні статусу репорту, ні боргу воно не змінює. Рядок потрібен, щоб перевірка входила в денний
/// ліміт, а повторний перегляд тих самих фото її не витрачав.
/// </summary>
public class PhotoComparison : ITenantOwned
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public required Guid ReportId { get; init; }
    public required Guid BeforeSessionId { get; init; }
    public required Guid AfterSessionId { get; init; }
    public required Guid RequestedByUserId { get; init; }
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;

    /// <summary>На фото той самий предмет і його видно достатньо, щоб порівнювати.</summary>
    public required bool Comparable { get; init; }

    /// <summary>Знахідки (JSON): опис українською й англійською та впевненість.</summary>
    public required string Findings { get; init; }
}
