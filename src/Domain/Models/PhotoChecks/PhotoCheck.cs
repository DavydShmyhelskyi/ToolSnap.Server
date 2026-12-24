namespace Domain.Models.PhotoChecks;

public static class PhotoCheckStatuses
{
    /// <summary>Ще не перевірено: чому — у <see cref="PhotoCheck.WaitReason"/>.</summary>
    public const string Waiting = "waiting";

    /// <summary>Інструмент той, нових пошкоджень не видно.</summary>
    public const string Clean = "clean";

    /// <summary>Є невідповідність чи пошкодження: вирішує адміністратор.</summary>
    public const string Attention = "attention";

    /// <summary>Перевірити не вдалося й уже не вдасться (фото непридатні або минув строк).</summary>
    public const string Unverified = "unverified";
}

public static class PhotoCheckWaits
{
    /// <summary>Щойно створено або розпізнавання ще триває.</summary>
    public const string Queue = "queue";

    /// <summary>Денний ліміт компанії вичерпано: продовжимо завтра.</summary>
    public const string Limit = "limit";

    /// <summary>Gemini не відповідає або не налаштований: спробуємо пізніше.</summary>
    public const string Unavailable = "unavailable";
}

public static class PhotoCheckDecisions
{
    public const string Confirmed = "confirmed";
    public const string Rejected = "rejected";
}

/// <summary>
/// Перевірка фото однієї видачі, повернення чи прийняття інструмента: чи на знімку вибраний інструмент і чи немає
/// нових пошкоджень порівняно з попереднім фото. Лише підказка адміністратору: ні самої дії, ні статусу
/// інструмента, ні боргу вона не змінює.
/// </summary>
public class PhotoCheck : ITenantOwned
{
    /// <summary>Довше не пробуємо: фото вже нікому не допоможе.</summary>
    public static readonly TimeSpan GiveUpAfter = TimeSpan.FromDays(7);

    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }

    /// <summary>Запис, про дію з яким ідеться: <c>AttentionSubjects</c>.</summary>
    public required string SubjectType { get; init; }

    public required Guid SubjectId { get; init; }
    public required string Action { get; init; }
    public required Guid ToolId { get; init; }

    /// <summary>Хто взяв, повернув чи прийняв.</summary>
    public required Guid UserId { get; init; }

    public required Guid PhotoSessionId { get; init; }

    /// <summary>Попереднє фото того самого інструмента; <c>null</c> — порівнювати нема з чим.</summary>
    public Guid? PreviousSessionId { get; init; }

    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;

    public string Status { get; private set; } = PhotoCheckStatuses.Waiting;
    public string? WaitReason { get; private set; } = PhotoCheckWaits.Queue;
    public DateTime? NextAttemptAt { get; private set; } = DateTime.UtcNow;
    public DateTime? LockedUntil { get; private set; }

    /// <summary>Скільки разів поспіль Gemini був недоступний: від цього довшає пауза.</summary>
    public int Failures { get; private set; }

    public DateTime? FinishedAt { get; private set; }

    /// <summary>На фото інший інструмент чи інша модель.</summary>
    public bool Mismatch { get; private set; }

    /// <summary>Що розпізнано замість вибраного.</summary>
    public string? SeenTool { get; private set; }

    /// <summary>Коли фото порівняно з попереднім: цей день витрачає денний ліміт.</summary>
    public DateTime? ComparedAt { get; private set; }

    /// <summary>SHA-256 фото «до» і «після»: той самий набір удруге до Gemini не йде.</summary>
    public string? PhotosHash { get; private set; }

    /// <summary>На обох фото той самий предмет і його видно; <c>null</c> — не порівнювали.</summary>
    public bool? Comparable { get; private set; }

    /// <summary>Знахідки (JSON): опис українською й англійською та впевненість.</summary>
    public string? Findings { get; private set; }

    public bool Damaged { get; private set; }

    public string? Decision { get; private set; }
    public Guid? DecidedByUserId { get; private set; }
    public DateTime? DecidedAt { get; private set; }
    public string? DecisionNote { get; private set; }

    public bool GaveUp(DateTime now) => now - CreatedAt > GiveUpAfter;

    /// <summary>Перевірка чекає. Недоступність Gemini довшає паузу: 5, 10, 20… хвилин, не довше 6 годин.</summary>
    public void Wait(string reason, DateTime now, DateTime? until = null)
    {
        if (reason == PhotoCheckWaits.Unavailable) Failures++;
        WaitReason = reason;
        LockedUntil = null;
        NextAttemptAt = until ?? now + TimeSpan.FromMinutes(Math.Min(360, 5 * Math.Pow(2, Math.Min(Failures, 10) - 1)));
    }

    /// <summary>Місце в денному ліміті займаємо до запиту: два процеси не перевищать його разом.</summary>
    public void Reserve(string photosHash, DateTime now) => (PhotosHash, ComparedAt) = (photosHash, now);

    /// <summary>Запит не вдався: ліміту не витрачено.</summary>
    public void Release() => ComparedAt = null;

    public void Compared(string photosHash, bool comparable, string findings, bool damaged)
    {
        PhotosHash = photosHash;
        Comparable = comparable;
        Findings = findings;
        Damaged = damaged;
    }

    public void Recognized(bool mismatch, string? seenTool) => (Mismatch, SeenTool) = (mismatch, seenTool);

    /// <param name="verified"><c>false</c> — розпізнати інструмент так і не вдалося.</param>
    public void Finish(bool verified, DateTime now)
    {
        Status = Mismatch || Damaged ? PhotoCheckStatuses.Attention
            : verified ? PhotoCheckStatuses.Clean
            : PhotoCheckStatuses.Unverified;
        WaitReason = null;
        NextAttemptAt = null;
        LockedUntil = null;
        FinishedAt = now;
    }

    public void Decide(bool confirmed, Guid userId, string? note)
    {
        Decision = confirmed ? PhotoCheckDecisions.Confirmed : PhotoCheckDecisions.Rejected;
        DecidedByUserId = userId;
        DecidedAt = DateTime.UtcNow;
        DecisionNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }
}
