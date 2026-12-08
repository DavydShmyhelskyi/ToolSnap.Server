using Domain.Models.Companies;
using Domain.Models.DetectedTools;
using Domain.Models.Locations;
using Domain.Models.PhotoSessions;
using Domain.Models.Roles;
using Domain.Models.ToolAssignments;
using Domain.Models.ToolInfo;
using Domain.Models.Tools;
using Domain.Models.Users;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace ToolSnap.IntegrationTests;

/// <summary>
/// Основа для тестів на базі: окрема тимчасова компанія і транзакція, яка
/// наприкінці відкочується, тож база лишається недоторканою.
/// </summary>
public abstract class DbTestBase : IAsyncLifetime
{
    private IDbContextTransaction _transaction = null!;
    private readonly SchemaConsistencyTests.StubTenant _tenant = new();

    protected ApplicationDbContext Context { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(await TestDatabase.ReadyAsync())
            .UseSnakeCaseNamingConvention()
            .Options;

        Context = new ApplicationDbContext(options, _tenant, TestDatabase.Protector);
        _transaction = await Context.Database.BeginTransactionAsync();

        var company = Company.New(Unique("itest-co"));
        Context.Companies.Add(company);
        await Context.SaveChangesAsync();
        _tenant.CompanyId = company.Id;
    }

    public async Task DisposeAsync()
    {
        await _transaction.RollbackAsync();
        await _transaction.DisposeAsync();
        await Context.DisposeAsync();
    }

    protected static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}";

    protected async Task<User> SeedUserAsync()
    {
        var role = Role.New(Unique("itest-role"));
        var user = User.New("itest user", $"{Guid.NewGuid():N}@itest.local", role.Id, "password-123", isActive: true);
        Context.Roles.Add(role);
        Context.Users.Add(user);
        await Context.SaveChangesAsync();
        return user;
    }

    protected async Task<Location> SeedLocationAsync()
    {
        var locationType = LocationType.New(Unique("itest-loctype"));
        var location = Location.New(Unique("itest-location"), locationType.Id, null, 50.0, 30.0, isActive: true);
        Context.LocationTypes.Add(locationType);
        Context.Locations.Add(location);
        await Context.SaveChangesAsync();
        return location;
    }

    /// <summary>Інструмент, узятий користувачем: усе, що потрібно для повернення.</summary>
    protected async Task<(ToolAssignment Assignment, DetectedTool Detected, Location Location)> SeedTakenToolAsync(User user)
    {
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
        var location = await SeedLocationAsync();
        var assignment = ToolAssignment.New(detectedTool.Id, tool.Id, user.Id, location.Id, DateTime.UtcNow);

        Context.ToolTypes.Add(toolType);
        Context.Brands.Add(brand);
        Context.Models.Add(model);
        Context.ToolStatuses.Add(toolStatus);
        Context.Tools.Add(tool);
        Context.ActionTypes.Add(actionType);
        Context.PhotoSessions.Add(photoSession);
        Context.DetectedTools.Add(detectedTool);
        Context.ToolAssignments.Add(assignment);
        await Context.SaveChangesAsync();

        return (assignment, detectedTool, location);
    }
}
