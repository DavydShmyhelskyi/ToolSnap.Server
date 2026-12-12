using Application.Common.Evidence;
using Domain.Models.Evidence;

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

    Task<IReadOnlyList<ActionEvidence>> EvidenceAsync(string subjectType, Guid subjectId,
        CancellationToken cancellationToken);

    /// <returns><c>false</c> — позначки немає в цій компанії.</returns>
    Task<bool> ReviewAsync(Guid flagId, Guid userId, string? comment, CancellationToken cancellationToken);
}
