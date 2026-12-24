using Application.Common.Interfaces;
using Application.Common.Interfaces.Services;
using Domain.Models;
using Domain.Models.Companies;
using Domain.Models.Files;
using Domain.Models.Roles;
using Domain.Models.Users;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Showcase;

public class ShowcaseService(IServiceScopeFactory scopes, ILogger<ShowcaseService> logger) : IShowcase
{
    // Наповнення триває секунди; два одночасні натискання не мають створити дві презентації.
    // Між кількома екземплярами API те саме гарантує унікальний індекс companies.showcase_for_company_id.
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public async Task<ShowcaseInfo?> FindAsync(Guid realCompanyId, CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await CompanyOfAsync(db, realCompanyId, cancellationToken) is { } company
            ? await InfoAsync(company, cancellationToken)
            : null;
    }

    public async Task<ShowcaseInfo> EnsureAsync(Guid realCompanyId, CancellationToken cancellationToken)
    {
        await Gate.WaitAsync(cancellationToken);
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var company = await CompanyOfAsync(db, realCompanyId, cancellationToken);
            if (company is null)
            {
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
                company = Company.NewShowcase(realCompanyId);
                db.Companies.Add(company);
                await db.SaveChangesAsync(cancellationToken);
                await FillAsync(scope, company, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                logger.LogInformation("Створено презентацію {Showcase} для компанії {Company}.",
                    company.Id, realCompanyId);
            }

            return await InfoAsync(company, cancellationToken);
        }
        finally
        {
            Gate.Release();
        }
    }

    public async Task<ShowcaseInfo> ResetAsync(Guid realCompanyId, CancellationToken cancellationToken)
    {
        await Gate.WaitAsync(cancellationToken);
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var company = await CompanyOfAsync(db, realCompanyId, cancellationToken)
                          ?? throw new InvalidOperationException("Презентації ще немає.");

            List<string> files;
            await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
            {
                files = await ClearAsync(scope, db, company, cancellationToken);
                await FillAsync(scope, company, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }

            // Файли з диска — лише після коміту: інакше відкат лишив би записи без фото.
            var storage = scope.ServiceProvider.GetRequiredService<IFileStorage>();
            foreach (var key in files)
                await storage.DeleteAsync(key, cancellationToken);

            logger.LogInformation("Презентацію {Showcase} скинуто.", company.Id);
            return await InfoAsync(company, cancellationToken);
        }
        finally
        {
            Gate.Release();
        }
    }

    public async Task MoveHereAsync(
        Guid realCompanyId, double latitude, double longitude, CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (await CompanyOfAsync(db, realCompanyId, cancellationToken) is not { } company) return;
        scope.ServiceProvider.GetRequiredService<ITenantControl>().UseCompany(company.Id);
        var warehouse = await db.Locations.AsTracking()
            .FirstOrDefaultAsync(l => l.Name == ShowcaseSeeder.Warehouse, cancellationToken);
        if (warehouse is null) return;
        warehouse.Update(warehouse.Name, warehouse.LocationTypeId, warehouse.Address, latitude, longitude);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<(Guid CompanyId, ShowcaseUser User)?> ResolveAsync(
        Guid realCompanyId, Guid showcaseUserId, CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var id = new UserId(showcaseUserId);
        // Компанія користувача має бути презентацією саме цієї компанії: чужої не підставити.
        var found = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.Id == id && u.IsActive
                        && db.Companies.Any(c => c.Id == u.CompanyId && c.ShowcaseForCompanyId == realCompanyId))
            .Select(u => new { u.CompanyId, u.FullName, u.Role!.Title })
            .FirstOrDefaultAsync(cancellationToken);
        return found is null
            ? null
            : (found.CompanyId, new ShowcaseUser(showcaseUserId, found.FullName, found.Title));
    }

    private static Task<Company?> CompanyOfAsync(ApplicationDbContext db, Guid realCompanyId, CancellationToken ct) =>
        db.Companies.AsNoTracking().FirstOrDefaultAsync(c => c.ShowcaseForCompanyId == realCompanyId, ct);

    private async Task<ShowcaseInfo> InfoAsync(Company company, CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        scope.ServiceProvider.GetRequiredService<ITenantControl>().UseCompany(company.Id);
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var users = await db.Users.AsNoTracking()
            .Where(u => u.IsActive)
            .Select(u => new { u.Id, u.FullName, u.Role!.Title, u.CreatedAt })
            .ToListAsync(cancellationToken);
        return new ShowcaseInfo(company.Id, users.Count == 0 ? company.CreatedAt : users.Min(u => u.CreatedAt),
            users.OrderBy(u => u.Title == RoleNames.Owner ? 0 : 1).ThenBy(u => u.FullName)
                .Select(u => new ShowcaseUser(u.Id.Value, u.FullName, u.Title)).ToList());
    }

    private static async Task FillAsync(IServiceScope scope, Company company, CancellationToken cancellationToken)
    {
        scope.ServiceProvider.GetRequiredService<ITenantControl>().UseCompany(company.Id);
        await scope.ServiceProvider.GetRequiredService<ShowcaseSeeder>().SeedAsync(company.Id, cancellationToken);
    }

    // ---- скидання -------------------------------------------------------------

    /// <summary>
    /// Стирає рядки презентації з усіх таблиць компаній. Чиї це рядки, визначають ті самі
    /// фільтри, що ізолюють компанії одна від одної; без ознаки презентації — відмова.
    /// </summary>
    private static async Task<List<string>> ClearAsync(
        IServiceScope scope, ApplicationDbContext db, Company company, CancellationToken cancellationToken)
    {
        scope.ServiceProvider.GetRequiredService<ITenantControl>().UseCompany(company.Id);
        if (company.ShowcaseForCompanyId is null || db.CurrentCompanyId != company.Id || db.TenantIsolationDisabled)
            throw new InvalidOperationException("Скидати можна лише компанію для презентації.");

        var types = InDeletionOrder(db.Model.GetEntityTypes()
            .Where(t => t.GetDeclaredQueryFilters().Count > 0 && !t.IsOwned()).ToList());

        var fileIds = new List<StoredFileId>();
        foreach (var type in types)
            foreach (var key in type.GetForeignKeys().Where(k => k.PrincipalEntityType.ClrType == typeof(StoredFile)))
                fileIds.AddRange(await Call<List<StoredFileId>>(nameof(FileIdsAsync), type.ClrType,
                    db, key.Properties[0].Name, cancellationToken));

        foreach (var type in types)
            await Call<int>(typeof(ICompanyDictionaryEntry).IsAssignableFrom(type.ClrType)
                ? nameof(DeleteOwnEntriesAsync)
                : nameof(DeleteAsync), type.ClrType, db, company.Id, cancellationToken);

        var keys = new List<string>();
        foreach (var chunk in fileIds.Distinct().Chunk(200))
        {
            keys.AddRange(await db.Files.Where(f => chunk.Contains(f.Id)).Select(f => f.StorageKey)
                .ToListAsync(cancellationToken));
            await db.Files.Where(f => chunk.Contains(f.Id)).ExecuteDeleteAsync(cancellationToken);
        }

        db.ChangeTracker.Clear();
        return keys;
    }

    private static Task<T> Call<T>(string method, Type entity, params object[] arguments) =>
        (Task<T>)typeof(ShowcaseService)
            .GetMethod(method, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
            .MakeGenericMethod(entity).Invoke(null, arguments)!;

    private static async Task<List<StoredFileId>> FileIdsAsync<T>(
        ApplicationDbContext db, string property, CancellationToken cancellationToken) where T : class =>
        (await db.Set<T>().Select(e => EF.Property<StoredFileId?>(e, property)).ToListAsync(cancellationToken))
        .OfType<StoredFileId>().ToList();

    // Фільтр компанії діє й на DELETE: чужих рядків запит не бачить.
    private static Task<int> DeleteAsync<T>(ApplicationDbContext db, Guid companyId, CancellationToken ct)
        where T : class => db.Set<T>().ExecuteDeleteAsync(ct);

    // Довідники фільтр показує разом зі спільними записами — тут лише власні.
    private static Task<int> DeleteOwnEntriesAsync<T>(ApplicationDbContext db, Guid companyId, CancellationToken ct)
        where T : class, ICompanyDictionaryEntry =>
        db.Set<T>().Where(e => e.CompanyId == companyId).ExecuteDeleteAsync(ct);

    /// <summary>Спершу ті, на кого ніхто не посилається.</summary>
    private static List<IEntityType> InDeletionOrder(List<IEntityType> types)
    {
        var order = new List<IEntityType>();
        var seen = new HashSet<IEntityType>();

        void Visit(IEntityType type)
        {
            if (!seen.Add(type)) return;
            foreach (var dependent in type.GetReferencingForeignKeys()
                         .Select(k => k.DeclaringEntityType).Where(d => d != type && types.Contains(d)))
                Visit(dependent);
            order.Add(type);
        }

        types.ForEach(Visit);
        return order;
    }
}
