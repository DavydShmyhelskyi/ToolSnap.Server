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

    /// <summary>
    /// Те саме, але в межах денного ліміту: рахунок і додавання для однієї компанії йдуть по черзі,
    /// тож паралельні запити ліміт не обходять. <c>null</c> — ліміт вичерпано.
    /// </summary>
    Task<DetectionJob?> AddWithinLimitAsync(
        DetectionJob job, Guid companyId, DateTime since, int limit, CancellationToken cancellationToken);

    /// <summary>Повторює завершене без результату завдання в межах того самого ліміту.</summary>
    /// <returns><c>false</c> — ліміт вичерпано.</returns>
    Task<bool> RequeueWithinLimitAsync(
        DetectionJob job, Guid companyId, DateTime since, int limit, CancellationToken cancellationToken);

    /// <summary>
    /// Займає місце в денному ліміті: виконує <paramref name="reserve"/>, записує виклик і зберігає зміни під тим
    /// самим блокуванням, що й постановка розпізнавань.
    /// </summary>
    /// <returns><c>false</c> — ліміт вичерпано.</returns>
    Task<bool> ReserveCallAsync(Action reserve, Guid subjectId, Guid companyId, DateTime now, DateTime since, int limit,
        CancellationToken cancellationToken);

    /// <summary>Повертає останнє зайняте місце: до ШІ не звернулися або він відповів збоєм.</summary>
    Task RefundCallAsync(Guid subjectId, CancellationToken cancellationToken);

    /// <summary>
    /// Скільки разів поточна компанія зверталася до ШІ з <paramref name="since"/>: завдання
    /// розпізнавання, порівняння фото в репортах і в перевірках видач та повернень.
    /// </summary>
    Task<int> CountCreatedSinceAsync(DateTime since, CancellationToken cancellationToken);

    /// <summary>
    /// Захоплює до <paramref name="take"/> завдань (усіх компаній): у черзі й з настанням часу
    /// або з простроченою орендою. <c>FOR UPDATE SKIP LOCKED</c>, лічильник спроб +1. Однієї
    /// компанії в обробці (з чинною орендою, на всі процеси) — не більше <paramref name="perCompany"/>.
    /// </summary>
    Task<IReadOnlyList<DetectionJob>> ClaimAsync(DateTime now, int take, int perCompany, TimeSpan lease,
        CancellationToken cancellationToken);

    /// <summary>Готовий результат з тим самим ключем кешу (лише поточної компанії).</summary>
    Task<string?> FindCachedResultAsync(string imagesHash, Guid exceptJobId, CancellationToken cancellationToken);

    Task SaveAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Heartbeat: подовжує оренду до <paramref name="lockedUntil"/>, якщо завдання досі «processing»
    /// і досі наше (та сама спроба <paramref name="attempt"/>, ніхто не перехопив).
    /// </summary>
    /// <returns><c>false</c> — скасоване, завершене чи перехоплене іншим обробником.</returns>
    Task<bool> ExtendLeaseAsync(Guid id, int attempt, DateTime lockedUntil, CancellationToken cancellationToken);

    /// <summary>
    /// Повертає в чергу завдання, обробку якого перервала зупинка процесу: статус «queued», оренду
    /// знято, лічильник спроб — назад на 1 (перерване — не спроба). Лише якщо спроба досі наша.
    /// </summary>
    Task ReleaseAsync(Guid id, int attempt, DateTime now, CancellationToken cancellationToken);

    /// <summary>
    /// Скасовує завдання, що ще в черзі чи обробляється (завершене не змінюється), і в тій самій
    /// транзакції пропускає ще не надісланий push «результат готовий». Повторний виклик нічого
    /// не ламає.
    /// </summary>
    /// <returns><c>true</c> — завдання щойно скасовано.</returns>
    Task<bool> CancelAsync(Guid id, DateTime now, CancellationToken cancellationToken);

    /// <summary>
    /// Зберігає результат обробки, лише якщо завдання досі «processing» і досі наше — та сама спроба
    /// (його не скасували й не перехопив інший обробник, поки працював Gemini). Рядок блокується до кінця транзакції; <paramref name="alsoInTransaction"/>
    /// виконується в тій самій транзакції (постановка push).
    /// </summary>
    /// <returns><c>false</c> — завдання вже скасоване чи завершене іншим процесом; нічого не збережено.</returns>
    Task<bool> SaveIfStillProcessingAsync(DetectionJob job, Func<Task>? alsoInTransaction,
        CancellationToken cancellationToken);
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
