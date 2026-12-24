using System.Collections.Concurrent;
using Domain.Models.Users;

namespace Application.Common.Security;

/// <summary>Пороги тимчасового блокування входу паролем (налаштування «Login:*»).</summary>
public class LoginAttemptSettings
{
    /// <summary>Невдач для одного логіна з однієї адреси, після яких вхід блокується.</summary>
    public int MaxFailures { get; init; } = 5;

    /// <summary>Те саме для логіна з усіх адрес разом: захист від перебору з багатьох машин.</summary>
    public int MaxFailuresPerLogin { get; init; } = 50;

    /// <summary>Скільки разів за вікно людина може дізнатися, що пошта, телефон чи логін уже зайняті.</summary>
    public int MaxTakenLogins { get; init; } = 30;

    /// <summary>Вікно, у якому рахуються невдачі, і тривалість блокування.</summary>
    public int LockoutMinutes { get; init; } = 15;
}

/// <summary>
/// Лічильник невдалих входів у пам'яті процесу. Рахує за тим, що ввели, а не за знайденим
/// обліковим записом, тож відповідь не видає, чи запис існує. Перезапуск API скидає лічильник.
/// </summary>
public class LoginAttempts(LoginAttemptSettings settings, TimeProvider? time = null)
{
    private const int PruneAbove = 10_000;

    private sealed record Counter(int Count, DateTimeOffset Until);

    private readonly ConcurrentDictionary<string, Counter> _counters = new();
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    /// <summary>
    /// Займає спробу ще до перевірки пароля (паралельні запити не обходять ліміт).
    /// <c>false</c> — вхід тимчасово заблоковано.
    /// </summary>
    public bool TryBegin(string login, string? address)
    {
        var now = _time.GetUtcNow();
        if (_counters.Count > PruneAbove) Prune(now);

        var key = Key(login);
        return Take($"{key}|{address}", settings.MaxFailures, now)
               && Take(key, settings.MaxFailuresPerLogin, now);
    }

    /// <summary>
    /// Займає спробу перед перевіркою, чи вільний логін. Логіни унікальні в усій системі, тож відповідь «зайнято» видає,
    /// що людина є в якійсь компанії: перебирати номери так не можна. <c>false</c> — спроби вичерпано.
    /// </summary>
    public bool TryAskIfTaken(Guid askedBy)
    {
        var now = _time.GetUtcNow();
        if (_counters.Count > PruneAbove) Prune(now);
        return Take(TakenKey(askedBy), settings.MaxTakenLogins, now);
    }

    /// <summary>Логін виявився вільним: така відповідь нічого не видає, і спроба повертається.</summary>
    public void WasFree(Guid askedBy)
    {
        if (_counters.TryGetValue(TakenKey(askedBy), out var counter))
            _counters.TryUpdate(TakenKey(askedBy), counter with { Count = counter.Count - 1 }, counter);
    }

    private static string TakenKey(Guid askedBy) => $"taken@{askedBy}";

    /// <summary>Пароль правильний: рахунок починається спочатку.</summary>
    public void Succeeded(string login, string? address)
    {
        var key = Key(login);
        _counters.TryRemove($"{key}|{address}", out _);
        _counters.TryRemove(key, out _);
    }

    private bool Take(string key, int max, DateTimeOffset now)
    {
        var window = TimeSpan.FromMinutes(settings.LockoutMinutes);
        var counter = _counters.AddOrUpdate(key,
            _ => new Counter(1, now + window),
            (_, old) => old.Until <= now
                ? new Counter(1, now + window)
                // Блокування відлічується від спроби, що вичерпала ліміт; далі не подовжується.
                : new Counter(old.Count + 1, old.Count + 1 == max ? now + window : old.Until));

        return counter.Count <= max;
    }

    private void Prune(DateTimeOffset now)
    {
        foreach (var pair in _counters)
            if (pair.Value.Until <= now)
                _counters.TryRemove(pair.Key, out _);
    }

    /// <summary>Різні записи того самого логіна (регістр, формат телефону) — один ключ.</summary>
    private static string Key(string login) =>
        !login.Contains('@') && Logins.NormalizePhone(login) is { } phone
            ? phone
            : Logins.NormalizeUsername(login);
}
