namespace Domain.Models.Imports;

/// <summary>
/// Журнал імпорту з Excel: хто, коли й скільки рядків. Хеш файлу робить повторне
/// завантаження того самого файлу безпечним: нових записів воно не створює.
/// </summary>
public class ImportBatch : ITenantOwned
{
    public Guid Id { get; private set; }
    public Guid CompanyId { get; set; }
    public Guid UserId { get; private set; }
    public string Type { get; private set; }
    public string FileHash { get; private set; }
    public string Mode { get; private set; }
    public int Created { get; private set; }
    public int Updated { get; private set; }
    public int Skipped { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private ImportBatch(Guid id, Guid userId, string type, string fileHash, string mode,
        int created, int updated, int skipped, DateTime createdAt)
    {
        Id = id;
        UserId = userId;
        Type = type;
        FileHash = fileHash;
        Mode = mode;
        Created = created;
        Updated = updated;
        Skipped = skipped;
        CreatedAt = createdAt;
    }

    public static ImportBatch New(Guid userId, string type, string fileHash, string mode,
        int created, int updated, int skipped) =>
        new(Guid.NewGuid(), userId, type, fileHash, mode, created, updated, skipped, DateTime.UtcNow);
}
