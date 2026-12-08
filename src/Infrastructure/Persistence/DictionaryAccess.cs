using System.Linq.Expressions;
using Application.Common.Interfaces;
using Domain.Models;
using Domain.Models.Locations;
using Domain.Models.PhotoSessions;
using Domain.Models.Roles;
using Domain.Models.ToolInfo;
using Domain.Models.ToolPhotos;
using Domain.Models.Vehicles;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence;

public class DictionaryAccess(ApplicationDbContext context, ICurrentUser currentUser) : IDictionaryAccess
{
    public async Task<DictionaryRefusal?> CheckEditAsync<TEntry>(
        Expression<Func<TEntry, bool>> entry,
        Expression<Func<TEntry, bool>>? duplicate,
        CancellationToken cancellationToken)
        where TEntry : class
    {
        // Без відстеження: далі той самий запис завантажує й зберігає команда.
        var found = await context.Set<TEntry>().AsNoTracking().FirstOrDefaultAsync(entry, cancellationToken);
        if (found is null) return null;

        if (found is ICompanyDictionaryEntry { CompanyId: null } && currentUser.Role != RoleNames.AppDeveloper)
            return DictionaryRefusal.SystemEntry;

        if (IsProtected(found))
            return DictionaryRefusal.Protected;

        if (duplicate is not null && await context.Set<TEntry>().AnyAsync(duplicate, cancellationToken))
            return DictionaryRefusal.Duplicate;

        return null;
    }

    private static bool IsProtected<TEntry>(TEntry entry) => entry switch
    {
        ActionType action => SystemEntries.ActionTypes.Contains(action.Title),
        PhotoType photo => SystemEntries.PhotoTypes.Contains(photo.Title),
        ToolStatus status => SystemEntries.ToolStatuses.Contains(status.Title),
        VehicleStatus status => SystemEntries.VehicleStatuses.Contains(status.Title),
        Brand brand => brand is { CompanyId: null, Title: SystemEntries.GenericBrand },
        VehicleBrand brand => brand is { CompanyId: null, Title: SystemEntries.GenericBrand },
        Model model => model is { CompanyId: null, IsGeneric: true },
        VehicleModel model => model is { CompanyId: null, IsGeneric: true },
        LocationType type => type is { CompanyId: null, Title: SystemEntries.Warehouse },
        _ => false
    };
}
