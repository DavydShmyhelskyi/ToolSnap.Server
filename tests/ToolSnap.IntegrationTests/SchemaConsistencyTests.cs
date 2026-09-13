using Application.Common.Interfaces;
using Application.Common.Persistence;
using Application.Entities.Models.Commands;
using Domain.Models.Companies;
using Application.Entities.Models.Exceptions;
using Domain.Models.Locations;
using Domain.Models.PhotoSessions;
using Domain.Models.ToolAssignments;
using Domain.Models.DetectedTools;
using Domain.Models.ToolInfo;
using Domain.Models.ToolLiabilities;
using Domain.Models.Tools;
using Domain.Models.Roles;
using Domain.Models.Users;
using Infrastructure.Persistence;
using Infrastructure.Persistence.Queries;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace ToolSnap.IntegrationTests;

// Runs against the live dev database (docker container toolsnap-db).
// Every test opens a transaction that is rolled back on dispose, so the
// database is left untouched even when a test fails.
public sealed class SchemaConsistencyTests : IAsyncLifetime
{
    private const string ConnectionString =
        "Server=localhost;Port=5432;Database=toolsnap-db;User Id=postgres;Password=4321;TimeZone=UTC";

    private ApplicationDbContext _context = null!;
    private IDbContextTransaction _transaction = null!;
    private readonly StubTenant _tenant = new();

    internal sealed class StubTenant : ICurrentTenant
    {
        public Guid CompanyId { get; set; }
        public bool IsolationDisabled { get; set; }
    }

    public async Task InitializeAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options;

        _context = new ApplicationDbContext(options, _tenant);
        _transaction = await _context.Database.BeginTransactionAsync();

        // All test rows live in a throwaway company; the stub tenant makes the
        // global filter and SaveChanges stamping behave exactly as in production.
        var company = Company.New(Unique("itest-co"));
        _context.Companies.Add(company);
        await _context.SaveChangesAsync();
        _tenant.CompanyId = company.Id;
    }

    public async Task DisposeAsync()
    {
        await _transaction.RollbackAsync();
        await _transaction.DisposeAsync();
        await _context.DisposeAsync();
    }

    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}";

    [Fact]
    public async Task UpdatingModelToExistingTitle_ReturnsAlreadyExists_Not500()
    {
        var repo = new ModelRepository(_context);
        var brand = Brand.New(Unique("itest-brand"));
        var toolType = ToolType.New(Unique("itest-type"));
        _context.Brands.Add(brand);
        _context.ToolTypes.Add(toolType);
        await _context.SaveChangesAsync();

        var takenTitle = Unique("itest-model");
        var modelA = await repo.AddAsync(Model.New(takenTitle, brand.Id, toolType.Id), CancellationToken.None);
        var modelB = await repo.AddAsync(Model.New(Unique("itest-model"), brand.Id, toolType.Id), CancellationToken.None);

        var handler = new UpdateModelCommandHandler(
            new ModelQueries(_context),
            new BrandQueries(_context),
            new ToolTypeQueries(_context),
            repo);

        // Та сама назва в межах того ж (бренд, тип) - конфлікт.
        var result = await handler.Handle(
            new UpdateModelCommand
            {
                ModelId = modelB.Id.Value,
                Title = takenTitle,
                BrandId = brand.Id.Value,
                ToolTypeId = toolType.Id.Value
            },
            CancellationToken.None);

        Assert.True(result.IsLeft, "renaming to a taken title must fail");
        result.IfLeft(error => Assert.IsType<ModelAlreadyExistsException>(error));
        _ = modelA;
    }

    [Fact]
    public async Task SecondOpenLiabilityForSameAssignment_IsRejectedByUniqueIndex()
    {
        var (user, tool, assignment) = await SeedAssignmentGraphAsync();

        _ = tool;
        _context.ToolLiabilities.Add(ToolLiability.New(assignment.Id, user.Id, 100m));
        await _context.SaveChangesAsync();

        _context.ToolLiabilities.Add(ToolLiability.New(assignment.Id, user.Id, 100m));
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => _context.SaveChangesAsync());

        Assert.True(UniqueViolation.Is(ex), "second OPEN liability must hit ix_tool_liabilities_assignment_open");
    }

    [Fact]
    public async Task GetByUserIdAsync_FindsSessionsThroughAssignmentDetectedTools()
    {
        var (user, _, assignment) = await SeedAssignmentGraphAsync();

        var sessions = await new PhotoSessionsQueries(_context)
            .GetByUserIdAsync(user.Id, CancellationToken.None);

        // The repaired query must find the session whose detected tool the
        // user's assignment references (the old shadow-FK version returned nothing).
        var detectedTool = await _context.DetectedTools
            .SingleAsync(dt => dt.Id == assignment.TakenDetectedToolId);
        Assert.Contains(sessions, s => s.Id == detectedTool.PhotoSessionId);
    }

    // Minimal valid graph: role -> user; type+status -> tool; action type ->
    // photo session -> detected tool; location; assignment referencing them all.
    private async Task<(User User, Tool Tool, ToolAssignment Assignment)> SeedAssignmentGraphAsync()
    {
        var role = Role.New(Unique("itest-role"));
        var user = User.New("itest user", $"{Guid.NewGuid():N}@itest.local", role.Id, "password-123", isActive: true);
        var toolType = ToolType.New(Unique("itest-type"));
        var brand = Brand.New(Unique("itest-brand"));
        var model = Model.New(Unique("itest-model"), brand.Id, toolType.Id);
        var toolStatus = ToolStatus.New(Unique("itest-status"));
        var tool = Tool.New(model.Id, toolStatus.Id, price: 100m);
        var actionType = ActionType.New(Unique("itest-action"));
        var photoSession = PhotoSession.New(50.0, 30.0, actionType.Id);
        var detectedTool = DetectedTool.New(
            photoSession.Id, model.Id,
            typeText: null, brandText: null, modelText: null,
            serialNumber: null, confidence: 1.0f, redFlagged: false);
        var locationType = LocationType.New(Unique("itest-loctype"));
        var location = Location.New(Unique("itest-location"), locationType.Id, null, 50.0, 30.0, isActive: true);
        var assignment = ToolAssignment.New(detectedTool.Id, tool.Id, user.Id, location.Id, DateTime.UtcNow);

        _context.Roles.Add(role);
        _context.Users.Add(user);
        _context.ToolTypes.Add(toolType);
        _context.Brands.Add(brand);
        _context.Models.Add(model);
        _context.ToolStatuses.Add(toolStatus);
        _context.Tools.Add(tool);
        _context.ActionTypes.Add(actionType);
        _context.PhotoSessions.Add(photoSession);
        _context.DetectedTools.Add(detectedTool);
        _context.LocationTypes.Add(locationType);
        _context.Locations.Add(location);
        _context.ToolAssignments.Add(assignment);
        await _context.SaveChangesAsync();

        return (user, tool, assignment);
    }
}
