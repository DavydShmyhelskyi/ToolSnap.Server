using Domain.Models.Detection;
using Domain.Models.PhotoSessions;

namespace Application.Common.Interfaces.Repositories;

/// <summary>Черга розпізнавання <c>detection_jobs</c>. Читання — у межах поточної компанії.</summary>
public interface IDetectionJobs
{
    Task<DetectionJob?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Свіжий стан з бази, без кешу контексту (для очікування результату).</summary>
    Task<DetectionJob?> ReadAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Перше прочитання готового результату клієнтом: ставить <c>result_seen_at</c>, якщо його ще
    /// немає. Після цього push «результат готовий» не потрібен.
    /// </summary>
    Task MarkSeenAsync(Guid id, DateTime now, CancellationToken cancellationToken);

    Task<DetectionJob?> GetBySessionAsync(PhotoSessionId sessionId, CancellationToken cancellationToken);

    /// <summary>
    /// Додає завдання. Якщо паралельний запит уже створив завдання для цієї сесії, повертає те,
    /// а не друге.
    /// </summary>
    Task<DetectionJob> AddOrGetAsync(DetectionJob job, CancellationToken cancellationToken);

    /// <summary>Скільки завдань поточна компанія створила з <paramref name="since"/>.</summary>
    Task<int> CountCreatedSinceAsync(DateTime since, CancellationToken cancellationToken);

    /// <summary>
    /// Захоплює до <paramref name="take"/> завдань (усіх компаній): у черзі й з настанням часу
    /// або з простроченою орендою. <c>FOR UPDATE SKIP LOCKED</c>, лічильник спроб +1.
    /// </summary>
    Task<IReadOnlyList<DetectionJob>> ClaimAsync(DateTime now, int take, TimeSpan lease,
        CancellationToken cancellationToken);

    /// <summary>Готовий результат з тим самим ключем кешу (лише поточної компанії).</summary>
    Task<string?> FindCachedResultAsync(string imagesHash, Guid exceptJobId, CancellationToken cancellationToken);

    Task SaveAsync(CancellationToken cancellationToken);
}

/// <summary>Денний ліміт розпізнавань (рішення 2): системне значення й окремі для компаній.</summary>
public interface IDetectionLimits
{
    Task<int> SystemDefaultAsync(CancellationToken cancellationToken);

    Task SetSystemDefaultAsync(int dailyLimit, CancellationToken cancellationToken);

    Task<int?> CompanyOverrideAsync(Guid companyId, CancellationToken cancellationToken);

    Task SetCompanyAsync(Guid companyId, int dailyLimit, CancellationToken cancellationToken);

    /// <returns><c>false</c> — окремого значення не було.</returns>
    Task<bool> RemoveCompanyAsync(Guid companyId, CancellationToken cancellationToken);

    /// <summary>Окреме значення компанії, інакше системне.</summary>
    Task<int> EffectiveAsync(Guid companyId, CancellationToken cancellationToken);

    /// <summary>
    /// Лише ідентифікатор, назва й окремий ліміт кожної компанії — жодних інших даних
    /// (appdeveloper не має доступу до даних компаній).
    /// </summary>
    Task<IReadOnlyList<CompanyLimitRow>> CompaniesAsync(CancellationToken cancellationToken);

    Task<bool> CompanyExistsAsync(Guid companyId, CancellationToken cancellationToken);
}

public record CompanyLimitRow(Guid CompanyId, string Name, int? DailyLimit);
