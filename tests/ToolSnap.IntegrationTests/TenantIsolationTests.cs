using Application.Common.Persistence;
using Application.Entities.Brands.Commands;
using Application.Entities.Brands.Exceptions;
using Domain.Models.Companies;
using Domain.Models.ToolInfo;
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

    [Fact]
    public async Task CompanyB_CannotRead_CompanyAs_Rows()
    {
        ActAs(_companyA);
        var repo = new BrandRepository(_context);
        var brandA = await repo.AddAsync(Brand.New($"itest-iso-{Guid.NewGuid():N}"), CancellationToken.None);
        Assert.Equal(_companyA, brandA.CompanyId); // auto-stamped by SaveChanges

        ActAs(_companyB);
        var queries = new BrandQueries(_context);

        var visibleToB = await queries.GetAllAsync(CancellationToken.None);
        Assert.DoesNotContain(visibleToB, x => x.Id == brandA.Id);

        var byId = await queries.GetByIdAsync(brandA.Id, CancellationToken.None);
        Assert.True(byId.IsNone, "B must not resolve A's row even by primary key");
    }

    [Fact]
    public async Task CompanyB_CannotMutate_CompanyAs_Rows()
    {
        ActAs(_companyA);
        var repo = new BrandRepository(_context);
        var brandA = await repo.AddAsync(Brand.New($"itest-iso-{Guid.NewGuid():N}"), CancellationToken.None);

        ActAs(_companyB);
        var handler = new UpdateBrandCommandHandler(new BrandQueries(_context), repo);

        var result = await handler.Handle(
            new UpdateBrandCommand { BrandId = brandA.Id.Value, Title = $"hijacked-{Guid.NewGuid():N}" },
            CancellationToken.None);

        Assert.True(result.IsLeft, "cross-tenant update must fail");
        result.IfLeft(error => Assert.IsType<BrandNotFoundException>(error));

        // And A's row is untouched.
        ActAs(_companyA);
        var reloaded = await new BrandQueries(_context).GetByIdAsync(brandA.Id, CancellationToken.None);
        reloaded.IfSome(b => Assert.Equal(brandA.Title, b.Title));
        Assert.True(reloaded.IsSome);
    }

    [Fact]
    public async Task SameTitle_AllowedAcrossCompanies_RejectedWithinOne()
    {
        var sharedTitle = $"itest-shared-{Guid.NewGuid():N}";
        var repo = new BrandRepository(_context);

        ActAs(_companyA);
        var inA = await repo.AddAsync(Brand.New(sharedTitle), CancellationToken.None);

        // Same title in ANOTHER company: allowed by (company_id, title).
        ActAs(_companyB);
        var inB = await repo.AddAsync(Brand.New(sharedTitle), CancellationToken.None);
        Assert.Equal(_companyB, inB.CompanyId);
        Assert.Equal(_companyA, inA.CompanyId);

        // Same title AGAIN within company B: rejected by the composite unique index.
        var ex = await Assert.ThrowsAsync<DbUpdateException>(
            () => repo.AddAsync(Brand.New(sharedTitle), CancellationToken.None));
        Assert.True(UniqueViolation.Is(ex));
    }
}
