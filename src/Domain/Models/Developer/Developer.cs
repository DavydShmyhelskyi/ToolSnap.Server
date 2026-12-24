using Domain.Models.Files;

namespace Domain.Models.Developer;

/// <summary>Доступ розробника до даних компанії: одноразовий код, дозволи, строк.</summary>
public class DeveloperGrant
{
    public const int MaxAttempts = 5;
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromHours(24);

    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid CompanyId { get; init; }
    public required Guid CreatedByUserId { get; init; }

    /// <summary>Перші знаки коду: за ними шукаємо доступ, щоб рахувати невдалі спроби.</summary>
    public required string CodeId { get; init; }

    /// <summary>SHA-256 секретної частини; сам код ніде не зберігається.</summary>
    public required string CodeHash { get; init; }

    public int Attempts { get; set; }

    /// <summary>JSON: ключ пункту меню → <c>view</c> або <c>edit</c>.</summary>
    public required string Permissions { get; init; }

    public required int DurationHours { get; init; }
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public Guid? DeveloperUserId { get; private set; }
    public DateTime? ActivatedAt { get; private set; }
    public DateTime? ExpiresAt { get; private set; }
    public DateTime? RevokedAt { get; set; }

    /// <summary>Код ще можна ввести.</summary>
    public bool CodeUsable(DateTime now) =>
        ActivatedAt is null && RevokedAt is null && Attempts < MaxAttempts && now - CreatedAt < CodeLifetime;

    public bool Active(DateTime now) => RevokedAt is null && ExpiresAt > now;

    public void Activate(Guid developerUserId, DateTime now)
    {
        DeveloperUserId = developerUserId;
        ActivatedAt = now;
        ExpiresAt = now.AddHours(DurationHours);
    }
}

/// <summary>Журнал: вхід розробника та кожна його зміна.</summary>
public class DeveloperAudit
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid CompanyId { get; init; }
    public required Guid GrantId { get; init; }
    public required Guid DeveloperUserId { get; init; }
    public DateTime At { get; init; } = DateTime.UtcNow;

    /// <summary><c>enter</c> або метод запиту.</summary>
    public required string Method { get; init; }

    public required string Path { get; init; }
    public required int Status { get; init; }
}

public static class DeveloperRequestTypes
{
    public static readonly IReadOnlyList<string> All = ["contour", "bug", "idea", "urgent"];
}

public static class DeveloperRequestStatuses
{
    public const string New = "new";
    public static readonly IReadOnlyList<string> All = [New, "in_progress", "done"];
}

/// <summary>«Запит розробнику» від власника компанії чи адміністратора.</summary>
public class DeveloperRequest : ITenantOwned
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public required Guid AuthorUserId { get; init; }
    public required string Type { get; init; }
    public required string Text { get; init; }
    public StoredFileId? FileId { get; init; }
    public string Status { get; set; } = DeveloperRequestStatuses.New;
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public StoredFile? File { get; private set; }

    public static string StoragePrefix(Guid id) => $"developer-requests/{id}";
}
