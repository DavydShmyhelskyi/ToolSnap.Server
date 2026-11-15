using Domain.Models.Files;
using Domain.Models.Users;
using Domain.Models.Vehicles;
using Infrastructure.Persistence.Queries;
using Xunit;

namespace ToolSnap.IntegrationTests;

// Списки транспорту для працівника: лише його передачі та його заправки.
public sealed class VehicleOwnDataQueryTests : DbTestBase
{
    private async Task<VehicleAssignment> SeedVehicleAssignmentAsync(User user)
    {
        var brand = VehicleBrand.New(Unique("itest-vbrand"));
        var category = VehicleCategory.New(Unique("itest-vcat"), VehicleUsageUnit.Kilometers);
        var status = VehicleStatus.New(Unique("itest-vstatus"));
        var model = VehicleModel.New(Unique("itest-vmodel"), brand.Id, category.Id);
        var vehicle = Vehicle.New(model.Id, status.Id, plateNumber: Guid.NewGuid().ToString("N")[..8]);
        var location = await SeedLocationAsync();
        var assignment = VehicleAssignment.New(vehicle.Id, user.Id, location.Id);

        Context.VehicleBrands.Add(brand);
        Context.VehicleCategories.Add(category);
        Context.VehicleStatuses.Add(status);
        Context.VehicleModels.Add(model);
        Context.Vehicles.Add(vehicle);
        Context.VehicleAssignments.Add(assignment);
        await Context.SaveChangesAsync();
        return assignment;
    }

    [Fact]
    public async Task TransfersForUser_ContainOnlyThoseHeSentOrReceives()
    {
        var me = await SeedUserAsync();
        var colleague = await SeedUserAsync();
        var stranger = await SeedUserAsync();
        var mine = await SeedVehicleAssignmentAsync(me);
        var theirs = await SeedVehicleAssignmentAsync(colleague);
        var foreign = await SeedVehicleAssignmentAsync(stranger);

        var sent = VehicleTransfer.New(mine.Id, me.Id, colleague.Id);
        var incoming = VehicleTransfer.New(theirs.Id, colleague.Id, me.Id);
        var notMine = VehicleTransfer.New(foreign.Id, stranger.Id, colleague.Id);
        Context.VehicleTransfers.AddRange(sent, incoming, notMine);
        await Context.SaveChangesAsync();

        var result = await new VehicleOperationQueries(Context)
            .GetTransfersForUserAsync(me.Id, CancellationToken.None);

        Assert.Equal(
            new[] { sent.Id, incoming.Id }.OrderBy(id => id.Value),
            result.Select(t => t.Id).OrderBy(id => id.Value));
    }

    [Fact]
    public async Task FuelLogsByUser_ContainOnlyHisOwn()
    {
        var me = await SeedUserAsync();
        var colleague = await SeedUserAsync();
        var assignment = await SeedVehicleAssignmentAsync(me);

        var receiptMine = StoredFile.New("receipts", "a.jpg", "image/jpeg", 1);
        var receiptTheirs = StoredFile.New("receipts", "b.jpg", "image/jpeg", 1);
        // Дробові літри мають зберігатися без втрат.
        var mine = FuelLog.New(assignment.VehicleId, me.Id, FuelKind.Diesel, 45.5m, 2500.75m, receiptMine.Id, DateTime.UtcNow);
        var theirs = FuelLog.New(assignment.VehicleId, colleague.Id, FuelKind.Diesel, 10m, 500m, receiptTheirs.Id, DateTime.UtcNow);
        Context.Files.AddRange(receiptMine, receiptTheirs);
        Context.FuelLogs.AddRange(mine, theirs);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        var result = await new VehicleOperationQueries(Context)
            .GetFuelLogsByUserAsync(me.Id, CancellationToken.None);

        var log = Assert.Single(result);
        Assert.Equal(mine.Id, log.Id);
        Assert.Equal(45.5m, log.Liters);
    }
}
