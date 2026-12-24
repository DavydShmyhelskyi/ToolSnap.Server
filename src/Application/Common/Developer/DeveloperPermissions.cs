using System.Text.RegularExpressions;

namespace Application.Common.Developer;

/// <summary>Пункт дерева доступу: ключ, як у меню панелі, і маршрути, які він відкриває.</summary>
public record DeveloperSection(string Key, string Group, string? View, string? Edit, bool Sensitive = false);

/// <summary>
/// Єдине місце відповідності «пункт меню → маршрути». Усе, чого тут немає, розробникові
/// заборонено. Паролі, токени, коди, ролі, видача доступів і платежі не входять ніколи.
/// </summary>
public static partial class DeveloperPermissions
{
    public const string ViewLevel = "view";
    public const string EditLevel = "edit";

    private const string Dictionaries =
        "tool-types|tool-subtypes|brands|models|tool-statuses|location-types|action-types|photo-types|" +
        "vehicle-brands|vehicle-models|vehicle-categories|vehicle-statuses|vehicle-document-types";

    public static readonly IReadOnlyList<DeveloperSection> Sections =
    [
        new("overview", "overview", "^(statistics/company|statistics/locations|fleet-stats)$", null),
        new("tools.catalog", "tools", "^tools(/|$)", "^tools(/|$)"),
        new("tools.assignments", "tools", "^(tool-assignments|attention-flags|photo-checks)(/|$)", "^(tool-assignments|attention-flags|photo-checks)(/|$)"),
        new("tools.transfers", "tools", "^tool-transfers(/|$)", "^tool-transfers(/|$)"),
        new("tools.photos", "tools", "^(tool-photos|photo-sessions|photos-for-detection)(/|$)", "^tool-photos(/|$)"),
        new("tools.detected", "tools", "^detected-tools(/|$)", "^detected-tools(/|$)"),
        new("fleet.vehicles", "fleet", "^(vehicles|vehicle-photos)(/|$)", "^(vehicles|vehicle-photos)(/|$)"),
        new("fleet.assignments", "fleet", "^vehicle-assignments(/|$)", "^vehicle-assignments(/|$)"),
        new("fleet.transfers", "fleet", "^vehicle-transfers(/|$)", "^vehicle-transfers(/|$)"),
        new("fleet.couplings", "fleet", "^vehicle-couplings(/|$)", "^vehicle-couplings(/|$)"),
        new("fleet.maintenance", "fleet", "^vehicle-maintenance(/|$)", "^vehicle-maintenance(/|$)"),
        new("fleet.documents", "fleet", "^vehicle-documents(/|$)", "^vehicle-documents(/|$)"),
        new("fleet.fuel", "fleet", "^fuel-logs(/|$)", "^fuel-logs(/|$)"),
        new("damage.liabilities", "damage", "^tool-valuations/liabilities(/|$)", "^tool-valuations/liabilities(/|$)", true),
        new("damage.reports", "damage", "^damage-reports(/|$)", "^damage-reports(/|$)"),
        new("damage.overdue", "damage", "^overdue-report(/|$)", null),
        new("damage.valuation", "damage", "^tool-valuations/(inventory|worker)(/|$)", null, true),
        new("work.reports", "work", "^work-reports(/|$)", "^work-reports(/|$)"),
        new("work.rentals", "work", "^(rentals|renters|statistics/rentals)(/|$)", "^(rentals|renters)(/|$)", true),
        new("people.users", "people", @"^users(/\{[^}]+\}(/devices)?)?$", @"^users/\{[^}]+\}/(activate|deactivate)$"),
        new("people.hours", "people", "^(work-shifts|statistics/work-time|statistics/workers|edit-policy)(/|$)", "^(work-shifts|edit-policy)(/|$)", true),
        new("people.sync", "people", "^sync/problems(/|$)", "^sync/problems(/|$)"),
        new("people.locations", "people", "^locations(/|$)", "^locations(/|$)"),
        new("settings.dictionaries", "settings", $"^({Dictionaries})(/|$)", $"^({Dictionaries})(/|$)"),
        new("settings.import", "settings", @"^import/(schemas$|(tools|locations|vehicles)/)", @"^import/(tools|locations|vehicles)/"),
        new("settings.contours", "settings", "^contours(/|$)", "^contours/(vehicle-categories|tool-types)/"),
        new("settings.modules", "settings", "^modules(/|$)", "^modules(/|$)")
    ];

    /// <summary>Читання, без якого не показати жоден екран: спільні довідники, модулі, власний профіль.</summary>
    [GeneratedRegex($"^({Dictionaries}|modules|auth/profile|auth/preferences)(/|$)")]
    private static partial Regex AlwaysReadable();

    public static bool IsValid(string key, string level)
    {
        var section = Sections.FirstOrDefault(s => s.Key == key);
        return section is not null
               && (level == ViewLevel && section.View is not null || level == EditLevel && section.Edit is not null);
    }

    public static bool Allows(IReadOnlyDictionary<string, string> granted, string method, string template)
    {
        var read = method is "GET" or "HEAD";
        if (read && AlwaysReadable().IsMatch(template))
            return true;

        return Sections.Any(section =>
            granted.TryGetValue(section.Key, out var level)
            && (read ? section.View : level == EditLevel ? section.Edit : null) is { } pattern
            && Regex.IsMatch(template, pattern));
    }
}
