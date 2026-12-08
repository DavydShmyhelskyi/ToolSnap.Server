using Domain.Models.Files;
using Domain.Models.Users;

namespace Domain.Models.Sync;

public static class SyncStatuses
{
    public const string Applied = "applied";
    public const string Rejected = "rejected";

    /// <summary>Надіслана з вимкненого пристрою: не виконана, чекає на адміністратора.</summary>
    public const string Review = "review";

    /// <summary>Сервер не зміг обробити зараз: телефон має спробувати пізніше. У базу не пишеться.</summary>
    public const string Retry = "retry";
}

/// <summary>
/// Дія, виконана на телефоні. Ключ — UUID, який дав телефон: повторна відправка
/// повертає збережений підсумок і нічого не виконує вдруге.
/// </summary>
public class SyncAction : ITenantOwned
{
    public Guid Id { get; private set; }
    public Guid CompanyId { get; set; }
    public UserId UserId { get; private set; }
    public string Type { get; private set; }

    /// <summary>Коли дію зроблено на телефоні (за його годинником).</summary>
    public DateTime OccurredAt { get; private set; }

    /// <summary>Коли її отримав сервер.</summary>
    public DateTime ReceivedAt { get; private set; }

    public string Status { get; private set; }

    /// <summary>Чому не прийнята — текст для людини.</summary>
    public string? Error { get; private set; }

    /// <summary>Що саме намагалися зробити — для адміністратора.</summary>
    public string? Summary { get; private set; }

    /// <summary>Створений запис (наприклад, передача): на нього посилаються наступні дії.</summary>
    public Guid? ResultId { get; private set; }

    public StoredFileId? FileId { get; private set; }

    /// <summary>Коли адміністратор позначив проблему переглянутою.</summary>
    public DateTime? ResolvedAt { get; private set; }

    public User? User { get; private set; }
    public StoredFile? File { get; private set; }

    private SyncAction(Guid id, UserId userId, string type, DateTime occurredAt, DateTime receivedAt,
        string status, string? error, string? summary, Guid? resultId)
    {
        Id = id;
        UserId = userId;
        Type = type;
        OccurredAt = occurredAt;
        ReceivedAt = receivedAt;
        Status = status;
        Error = error;
        Summary = summary;
        ResultId = resultId;
    }

    public static SyncAction New(Guid id, UserId userId, string type, DateTime occurredAt, string status,
        string? error = null, string? summary = null, Guid? resultId = null)
        => new(id, userId, type.Length > 40 ? type[..40] : type, occurredAt, DateTime.UtcNow,
            status, Limit(error), Limit(summary), resultId);

    public void AttachFile(StoredFileId fileId) => FileId = fileId;

    public void Resolve() => ResolvedAt ??= DateTime.UtcNow;

    private static string? Limit(string? text) => text is { Length: > 500 } ? text[..500] : text;
}
