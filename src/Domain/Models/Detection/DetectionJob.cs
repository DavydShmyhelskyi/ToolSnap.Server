using Domain.Models.PhotoSessions;
using Domain.Models.Users;

namespace Domain.Models.Detection;

public static class DetectionJobStatuses
{
    public const string Queued = "queued";
    public const string Processing = "processing";
    public const string Succeeded = "succeeded";

    /// <summary>Повторювати немає сенсу (наприклад, у сесії немає фото).</summary>
    public const string Failed = "failed";

    /// <summary>Вичерпано спроби після тимчасових збоїв.</summary>
    public const string Dead = "dead";

    /// <summary>Скасовано власником до завершення: результат не потрібен, push не надсилається.</summary>
    public const string Cancelled = "cancelled";
}

/// <summary>
/// Завдання розпізнавання інструментів на фото однієї сесії зйомки. Одна сесія — одне
/// завдання: повторний запит повертає те саме, і другого платного виклику Gemini немає.
/// </summary>
public class DetectionJob : ITenantOwned
{
    /// <summary>Скільки разів пробуємо після тимчасових збоїв, перш ніж здатися.</summary>
    public const int MaxAttempts = 4;

    /// <summary>Версія формату <see cref="Result"/> (поле <c>v</c> у контракті).</summary>
    public const int CurrentContractVersion = 1;

    public Guid Id { get; private set; }
    public Guid CompanyId { get; set; }
    public UserId UserId { get; private set; }
    public PhotoSessionId PhotoSessionId { get; private set; }
    public string Status { get; private set; }
    public int Attempts { get; private set; }
    public DateTime NextAttemptAt { get; private set; }
    public DateTime? LockedUntil { get; private set; }
    public int ContractVersion { get; private set; }

    /// <summary>JSON результату: <c>{"v":1,"detections":[...],"raw":"..."}</c>.</summary>
    public string? Result { get; private set; }

    public string? Error { get; private set; }

    /// <summary>Хеш фото + версії промпта + моделі: ключ кешу результатів.</summary>
    public string? ImagesHash { get; private set; }

    public DateTime CreatedAt { get; private set; }
    public DateTime? FinishedAt { get; private set; }

    /// <summary>Коли клієнт уперше забрав результат (тоді push «результат готовий» не потрібен).</summary>
    public DateTime? ResultSeenAt { get; private set; }

    // Для EF.
    private DetectionJob()
    {
        UserId = null!;
        PhotoSessionId = null!;
        Status = DetectionJobStatuses.Queued;
    }

    public static DetectionJob New(UserId userId, PhotoSessionId photoSessionId, DateTime now)
        => new()
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            PhotoSessionId = photoSessionId,
            Status = DetectionJobStatuses.Queued,
            NextAttemptAt = now,
            CreatedAt = now,
            ContractVersion = CurrentContractVersion
        };

    /// <summary>Звірка дії, а не запит людини: push «результат готовий» не потрібен.</summary>
    public bool IsVerification { get; private set; }

    public static DetectionJob NewVerification(UserId userId, PhotoSessionId photoSessionId, DateTime now)
    {
        var job = New(userId, photoSessionId, now);
        job.IsVerification = true;
        return job;
    }

    public const string NoPhotosError = "У сесії немає фото.";

    /// <summary>
    /// Результату немає, але не через самі фото: Gemini не відповідав, не налаштований чи запит скасували. Таку
    /// звірку можна повторити пізніше.
    /// </summary>
    public bool CanRetryLater => Status is DetectionJobStatuses.Dead or DetectionJobStatuses.Cancelled
        || (Status == DetectionJobStatuses.Failed && Error != NoPhotosError && Error?.Contains("(400)") != true);

    /// <summary>Повторити як звірку. День повтору стає днем завдання: саме його ліміт витрачає новий запит.</summary>
    public void Requeue(DateTime now)
    {
        Status = DetectionJobStatuses.Queued;
        IsVerification = true;
        Attempts = 0;
        Error = null;
        FinishedAt = null;
        LockedUntil = null;
        NextAttemptAt = now;
        CreatedAt = now;
    }

    public bool IsFinished => Status is DetectionJobStatuses.Succeeded
        or DetectionJobStatuses.Failed or DetectionJobStatuses.Dead or DetectionJobStatuses.Cancelled;

    public void RememberImagesHash(string hash) => ImagesHash = hash;

    public void Succeed(string resultJson, DateTime now)
    {
        Status = DetectionJobStatuses.Succeeded;
        Result = resultJson;
        Error = null;
        FinishedAt = now;
        LockedUntil = null;
    }

    /// <summary>Остаточна помилка: повтор не допоможе.</summary>
    public void Fail(string error, DateTime now)
    {
        Status = DetectionJobStatuses.Failed;
        Error = Trim(error);
        FinishedAt = now;
        LockedUntil = null;
    }

    /// <summary>
    /// Тимчасовий збій: ще одна спроба після <paramref name="retryAfter"/> або наростаючої паузи
    /// (5, 10, 20 с); після <see cref="MaxAttempts"/> — <c>dead</c>.
    /// </summary>
    public void Retry(string error, DateTime now, TimeSpan? retryAfter = null)
    {
        Error = Trim(error);
        LockedUntil = null;
        if (Attempts >= MaxAttempts)
        {
            Status = DetectionJobStatuses.Dead;
            FinishedAt = now;
            return;
        }

        Status = DetectionJobStatuses.Queued;
        NextAttemptAt = now + (retryAfter ?? TimeSpan.FromSeconds(5 * Math.Pow(2, Math.Max(0, Attempts - 1))));
    }

    /// <returns><c>true</c>, якщо це перше прочитання результату.</returns>
    public bool MarkSeen(DateTime now)
    {
        if (ResultSeenAt is not null || Status != DetectionJobStatuses.Succeeded)
            return false;
        ResultSeenAt = now;
        return true;
    }

    private static string Trim(string error) => error.Length <= 500 ? error : error[..500];
}

/// <summary>
/// Звернення до ШІ, яке витратило місце в денному ліміті. Окремий запис, а не підрахунок завдань: видалення сесії, фото
/// чи працівника не повертає вже витраченого.
/// </summary>
public class AiCall : ITenantOwned
{
    public Guid Id { get; private set; }
    public Guid CompanyId { get; set; }

    /// <summary>Завдання чи порівняння, для якого зайнято місце. Без зовнішнього ключа: запис переживає його видалення.</summary>
    public Guid SubjectId { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public static AiCall New(Guid subjectId, DateTime now) =>
        new() { Id = Guid.NewGuid(), SubjectId = subjectId, CreatedAt = now };
}

/// <summary>Окреме значення денного ліміту розпізнавань для компанії (рішення 2).</summary>
public class CompanyDetectionLimit
{
    public Guid CompanyId { get; private set; }
    public int DailyLimit { get; private set; }

    private CompanyDetectionLimit(Guid companyId, int dailyLimit)
    {
        CompanyId = companyId;
        DailyLimit = dailyLimit;
    }

    public static CompanyDetectionLimit New(Guid companyId, int dailyLimit) => new(companyId, dailyLimit);

    public void Change(int dailyLimit) => DailyLimit = dailyLimit;
}

/// <summary>Системне налаштування «ключ — значення» (наприклад, типовий денний ліміт розпізнавань).</summary>
public class SystemSetting
{
    public const string DetectionDailyLimit = "detection.daily_limit";

    public string Key { get; private set; }
    public string Value { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private SystemSetting(string key, string value, DateTime updatedAt)
    {
        Key = key;
        Value = value;
        UpdatedAt = updatedAt;
    }

    public static SystemSetting New(string key, string value) => new(key, value, DateTime.UtcNow);

    public void Change(string value)
    {
        Value = value;
        UpdatedAt = DateTime.UtcNow;
    }
}
