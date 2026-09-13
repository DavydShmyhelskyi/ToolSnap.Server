using Application.Common.Persistence;
using Domain.Models.Companies;
using Domain.Models.ToolInfo;
using Domain.Models.ToolPhotos;
using Domain.Models.Tools;
using Domain.Models.Files;
using Infrastructure.Persistence;
using Infrastructure.Persistence.Queries;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace ToolSnap.IntegrationTests;

// THE key multi-tenancy proof: two companies, one context, tenant switched via
// the stub accessor exactly as the JWT claim would switch it per request.
// Everything runs in a rolled-back transaction against the live dev DB.
//
// Після нормалізації company_id лишився лише на коренях володіння
// (users, tools, locations, photo_sessions). Дочірні таблиці своєї колонки не
// мають, тому ізоляція для них перевіряється через власника (tool_photos ->
// tools.company_id), а довідники (brands/models/tool_types/...) стали
// глобальними - для них ізоляції немає за задумом.
public sealed class TenantIsolationTests : IAsyncLifetime
{
    private const string ConnectionString =
        "Server=localhost;Port=5432;Database=toolsnap-db;User Id=postgres;Password=4321;TimeZone=UTC";

    private ApplicationDbContext _context = null!;
    private IDbContextTransaction _transaction = null!;
    private readonly SchemaConsistencyTests.StubTenant _tenant = new();
    private Guid _companyA;
    private Guid _companyB;

    public async Task InitializeAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options;

        _context = new ApplicationDbContext(options, _tenant);
        _transaction = await _context.Database.BeginTransactionAsync();

        var a = Company.New($"itest-co-a-{Guid.NewGuid():N}");
        var b = Company.New($"itest-co-b-{Guid.NewGuid():N}");
        _context.Companies.AddRange(a, b);
        await _context.SaveChangesAsync();
        _companyA = a.Id;
        _companyB = b.Id;
    }

    public async Task DisposeAsync()
    {
        await _transaction.RollbackAsync();
        await _transaction.DisposeAsync();
        await _context.DisposeAsync();
    }

    private void ActAs(Guid companyId) => _tenant.CompanyId = companyId;

    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}";

    // Каталог глобальний, тому створюється один раз і видимий обом компаніям.
    private async Task<(Model Model, ToolStatus Status)> SeedCatalogAsync()
    {
        var brand = Brand.New(Unique("itest-brand"));
        var toolType = ToolType.New(Unique("itest-type"));
        var model = Model.New(Unique("itest-model"), brand.Id, toolType.Id);
        var status = ToolStatus.New(Unique("itest-status"));

        _context.Brands.Add(brand);
        _context.ToolTypes.Add(toolType);
        _context.Models.Add(model);
        _context.ToolStatuses.Add(status);
        await _context.SaveChangesAsync();

        return (model, status);
    }

    [Fact]
    public async Task CompanyB_CannotRead_CompanyAs_Tools()
    {
        var (model, status) = await SeedCatalogAsync();

        ActAs(_companyA);
        var repo = new ToolsRepository(_context);
        var toolA = await repo.AddAsync(Tool.New(model.Id, status.Id, price: 100m), CancellationToken.None);
        Assert.Equal(_companyA, toolA.CompanyId); // auto-stamped by SaveChanges

        ActAs(_companyB);
        var queries = new ToolsQueries(_context);

        var visibleToB = await queries.GetAllAsync(CancellationToken.None);
        Assert.DoesNotContain(visibleToB, x => x.Id == toolA.Id);

        var byId = await queries.GetByIdAsync(toolA.Id, CancellationToken.None);
        Assert.True(byId.IsNone, "B must not resolve A's row even by primary key");
    }

    // Головна перевірка нового механізму: у tool_photos немає власного
    // company_id, компанія береться через tools.
    [Fact]
    public async Task CompanyB_CannotRead_CompanyAs_ToolPhotos_ThroughOwner()
    {
        var (model, status) = await SeedCatalogAsync();

        ActAs(_companyA);
        var tool = await new ToolsRepository(_context)
            .AddAsync(Tool.New(model.Id, status.Id, price: 100m), CancellationToken.None);

        var photoType = PhotoType.New(Unique("itest-phototype"));
        _context.PhotoTypes.Add(photoType);

        var file = StoredFile.New(ToolPhoto.StoragePrefix(tool.Id), "itest.jpg", "image/jpeg", 10);
        _context.Files.Add(file);
        await _context.SaveChangesAsync();

        var photo = ToolPhoto.New(tool.Id, photoType.Id, file.Id);
        _context.ToolPhotos.Add(photo);
        await _context.SaveChangesAsync();

        ActAs(_companyB);
        var visibleToB = await new ToolPhotosQueries(_context).GetAllAsync(CancellationToken.None);
        Assert.DoesNotContain(visibleToB, x => x.Id == photo.Id);

        ActAs(_companyA);
        var visibleToA = await new ToolPhotosQueries(_context).GetAllAsync(CancellationToken.None);
        Assert.Contains(visibleToA, x => x.Id == photo.Id);
    }

    // Довідники більше не належать компанії: спільні для всіх, а назва
    // унікальна глобально.
    [Fact]
    public async Task Dictionaries_AreGlobal_AndTitleIsUniqueAcrossCompanies()
    {
        var sharedTitle = Unique("itest-shared");
        var repo = new BrandRepository(_context);

        ActAs(_companyA);
        var inA = await repo.AddAsync(Brand.New(sharedTitle), CancellationToken.None);

        ActAs(_companyB);
        var visibleToB = await new BrandQueries(_context).GetByIdAsync(inA.Id, CancellationToken.None);
        Assert.True(visibleToB.IsSome, "довідник спільний: B бачить бренд, створений A");

        // Та сама назва вдруге - відхиляється глобальним унікальним індексом.
        var ex = await Assert.ThrowsAsync<DbUpdateException>(
            () => repo.AddAsync(Brand.New(sharedTitle), CancellationToken.None));
        Assert.True(UniqueViolation.Is(ex));
    }
}
