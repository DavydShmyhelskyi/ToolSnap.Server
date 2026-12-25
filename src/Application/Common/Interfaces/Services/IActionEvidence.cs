using Application.Common.Evidence;
using Domain.Models.Evidence;
using Domain.Models.PhotoChecks;

namespace Application.Common.Interfaces.Services;

public record EvidenceRecord(
    ActionEvidenceInput Input,
    string SubjectType,
    Guid SubjectId,
    string Action,
    Guid? PhotoSessionId,
    Guid? LocationId = null,
    Guid? ToolId = null,
    Guid? DetectedToolId = null);

/// <summary>
/// Кілька інструментів на одному знімку телефон надсилає окремими діями з тією самою
/// фотосесією: це та сама дія, якщо збігаються вид і час, а інструмент інший.
/// </summary>
public record PhotoReuse(string Action, Guid ToolId);

/// <param name="Seen">Що розпізнано замість вибраного.</param>
public record PhotoIdentity(PhotoIdentityState State, string? Seen = null);

public enum PhotoIdentityState
{
    /// <summary>Розпізнавання ще триває.</summary>
    Pending,

    /// <summary>Денний ліміт вичерпано.</summary>
    Limit,

    /// <summary>Gemini недоступний.</summary>
    Unavailable,

    /// <summary>Розпізнати не вдасться: фото непридатні або на них нічого не знайдено.</summary>
    Unknown,

    Same,
    Other
}

public record AttentionItem(AttentionFlag Flag, string? ReviewerName);

/// <summary>Докази дій (фото, місце, час) і позначки «потребує уваги».</summary>
public interface IActionEvidence
{
    /// <summary>
    /// Чи можна прийняти дію з такими фото. <c>null</c> — так; інакше текст відмови для людини.
    /// Викликається до зміни даних.
    /// </summary>
    Task<string?> CheckPhotoAsync(ActionEvidenceInput input, Guid? photoSessionId,
        IReadOnlyList<string> requiredKinds, CancellationToken cancellationToken, PhotoReuse? reuse = null);

    /// <summary>Пробіг чи мотогодини обов'язкові для техніки з лічильником (крім панелі).</summary>
    Task<string?> CheckVehicleAsync(ActionEvidenceInput input, Guid vehicleId, CancellationToken cancellationToken);

    /// <summary>Фото, яких вимагає техніка: чотири сторони й панель з лічильником.</summary>
    Task<IReadOnlyList<string>> VehiclePhotoKindsAsync(Guid vehicleId, CancellationToken cancellationToken);

    /// <summary>Зберігає доказ, ставить позначки й позначає фотосесію використаною.</summary>
    Task RecordAsync(EvidenceRecord record, CancellationToken cancellationToken);

    /// <summary>Позначки компанії; відкладені звірки з розпізнаванням довершуються тут.</summary>
    Task<IReadOnlyList<AttentionItem>> FlagsAsync(bool onlyOpen, CancellationToken cancellationToken);

    /// <summary>
    /// Чи на фото дії вибраний інструмент: бере результат розпізнавання, а якщо його немає чи воно не вдалося —
    /// ставить у чергу в межах денного ліміту.
    /// </summary>
    Task<PhotoIdentity> IdentifyAsync(PhotoCheck check, CancellationToken cancellationToken);

    /// <summary>
    /// Позначка «не перевірено» на дії: <c>true</c> — поставити, якщо її немає; <c>false</c> — прибрати, доки
    /// адміністратор її не переглянув.
    /// </summary>
    Task MarkNotVerifiedAsync(PhotoCheck check, bool notVerified, CancellationToken cancellationToken);

    Task<IReadOnlyList<ActionEvidence>> EvidenceAsync(string subjectType, Guid subjectId,
        CancellationToken cancellationToken);

    /// <summary>Позначка «вирішив сам щодо себе»; зберігається в транзакції команди.</summary>
    Task FlagSelfApprovedAsync(string subjectType, Guid subjectId, CancellationToken cancellationToken);

    /// <returns><c>false</c> — позначки немає в цій компанії.</returns>
    Task<bool> ReviewAsync(Guid flagId, Guid userId, string? comment, CancellationToken cancellationToken);
}
