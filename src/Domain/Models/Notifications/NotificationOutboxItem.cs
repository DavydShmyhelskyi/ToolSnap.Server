using Domain.Models.Users;

namespace Domain.Models.Notifications;

public static class OutboxStatuses
{
    public const string Pending = "pending";
    public const string Sent = "sent";

    /// <summary>Не вдалося, і більше не пробуємо (вичерпано спроби або застарілe).</summary>
    public const string Failed = "failed";

    /// <summary>Надсилати нікуди: у користувача немає (чи недійсний) ідентифікатор пристрою.</summary>
    public const string Skipped = "skipped";
}

public static class OutboxKinds
{
    public const string Deadline = "deadline";

    /// <summary>Розпізнавання завершилось, а клієнт результат ще не забрав (крок 7).</summary>
    public const string DetectionReady = "detection_ready";

    /// <summary>Нова передача отримувачу: не надсилається, якщо відповідь уже є або її скасували.</summary>
    public const string ToolTransferNew = "tool_transfer_new";

    public const string VehicleTransferNew = "vehicle_transfer_new";

    /// <summary>Відправнику: передачу прийнято чи відхилено.</summary>
    public const string TransferAnswer = "transfer_answer";

    public const string CriticalDamage = "critical_damage";

    /// <summary>Адміністрації: на фото дії інший інструмент або нове пошкодження.</summary>
    public const string PhotoCheck = "photo_check";

    /// <summary>Адміністрації: узяли техніку, яка в ремонті чи на ТО.</summary>
    public const string VehicleCondition = "vehicle_condition";
}

/// <summary>
/// Сповіщення, що чекає надсилання. Чергу бачить лише сервер. Унікальний
/// <see cref="DedupKey"/> не дає надіслати те саме двічі, зокрема після перезапуску.
/// </summary>
public class NotificationOutboxItem
{
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromHours(24);
    private const int MaxAttempts = 6;

    public Guid Id { get; private set; }
    public UserId UserId { get; private set; }

    /// <summary><c>deadline</c>, <c>subscription</c> тощо.</summary>
    public string Kind { get; private set; }

    public string DedupKey { get; private set; }

    /// <summary>Запис, про який нагадуємо (наприклад, видача): по успіху його позначають.</summary>
    public Guid? ReferenceId { get; private set; }

    public string Title { get; private set; }
    public string Body { get; private set; }
    public string Route { get; private set; }
    public string Status { get; private set; }
    public int Attempts { get; private set; }
    public DateTime NextAttemptAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? SentAt { get; private set; }
    public string? LastError { get; private set; }

    private NotificationOutboxItem(UserId userId, string kind, string dedupKey, Guid? referenceId,
        string title, string body, string route)
    {
        Id = Guid.NewGuid();
        UserId = userId;
        Kind = kind;
        DedupKey = dedupKey;
        ReferenceId = referenceId;
        Title = title;
        Body = body;
        Route = route;
        Status = OutboxStatuses.Pending;
        CreatedAt = DateTime.UtcNow;
        NextAttemptAt = CreatedAt;
    }

    public static NotificationOutboxItem New(UserId userId, string kind, string dedupKey, Guid? referenceId,
        string title, string body, string route)
        => new(userId, kind, dedupKey, referenceId, title, body, route);

    /// <summary>Сповіщення, яке не надсилається раніше за <paramref name="notBefore"/>.</summary>
    public static NotificationOutboxItem NewNotBefore(UserId userId, string kind, string dedupKey, Guid? referenceId,
        string title, string body, string route, DateTime notBefore)
        => new(userId, kind, dedupKey, referenceId, title, body, route) { NextAttemptAt = notBefore };

    public bool IsStale(DateTime now) => now - CreatedAt > GiveUpAfter;

    public void MarkSent(DateTime now)
    {
        Status = OutboxStatuses.Sent;
        SentAt = now;
        LastError = null;
    }

    /// <summary>Тимчасовий збій: повторимо з наростаючою паузою (1, 2, 4… хвилин).</summary>
    public void MarkRetry(DateTime now, string error)
    {
        Attempts++;
        LastError = error;
        if (Attempts >= MaxAttempts || IsStale(now))
        {
            Status = OutboxStatuses.Failed;
            return;
        }

        NextAttemptAt = now + TimeSpan.FromMinutes(Math.Pow(2, Attempts - 1));
    }

    /// <summary>Спробу не витрачено: адресата поки не можна дістати, перевіримо згодом.</summary>
    public void Postpone(DateTime now, TimeSpan delay, string reason)
    {
        LastError = reason;
        if (IsStale(now))
        {
            Status = OutboxStatuses.Skipped;
            return;
        }

        NextAttemptAt = now + delay;
    }

    public void Skip(string reason)
    {
        Status = OutboxStatuses.Skipped;
        LastError = reason;
    }
}
