namespace Application.Common.Interfaces.Services;

/// <summary>Людина з компанії для презентації: за неї можна показувати застосунок чи панель.</summary>
public record ShowcaseUser(Guid Id, string FullName, string Role);

/// <summary>Компанія для презентації; <see cref="CompanyId"/> ніколи не збігається зі справжньою.</summary>
public record ShowcaseInfo(Guid CompanyId, DateTime CreatedAt, IReadOnlyList<ShowcaseUser> Users);

/// <summary>
/// Окрема компанія з прикладами для показу. У кожної справжньої компанії своя, тож скидання
/// зачіпає лише її власну презентацію.
/// </summary>
public interface IShowcase
{
    /// <summary>Наявна презентація компанії або <c>null</c>.</summary>
    Task<ShowcaseInfo?> FindAsync(Guid realCompanyId, CancellationToken cancellationToken);

    /// <summary>Створює й наповнює презентацію, якщо її ще немає.</summary>
    Task<ShowcaseInfo> EnsureAsync(Guid realCompanyId, CancellationToken cancellationToken);

    /// <summary>Стирає лише дані презентації й наповнює її заново.</summary>
    Task<ShowcaseInfo> ResetAsync(Guid realCompanyId, CancellationToken cancellationToken);

    /// <summary>
    /// Переносить головний склад туди, де проходить показ: взяти інструмент можна лише
    /// поруч із локацією.
    /// </summary>
    Task MoveHereAsync(Guid realCompanyId, double latitude, double longitude, CancellationToken cancellationToken);

    /// <summary>Людина з презентації саме цієї компанії або <c>null</c>.</summary>
    Task<(Guid CompanyId, ShowcaseUser User)?> ResolveAsync(
        Guid realCompanyId, Guid showcaseUserId, CancellationToken cancellationToken);
}
