using Application.Entities.Locations.Commands;
using Domain.Models.Locations;
using Infrastructure.Persistence.Queries;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ToolSnap.IntegrationTests;

// Редагування локації зберігає перемикач «Активна».
public sealed class LocationUpdateTests : DbTestBase
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(null, true)] // поле не надіслане — активність лишається як була
    public async Task Update_AppliesIsActive_OnlyWhenSent(bool? sent, bool expected)
    {
        var location = await SeedLocationAsync(); // активна
        var handler = new UpdateLocationCommandHandler(
            new LocationsQueries(Context),
            new LocationsRepository(Context),
            new LocationTypeQueries(Context));

        var result = await handler.Handle(Command(location, sent), CancellationToken.None);

        Assert.True(result.IsRight);
        Assert.Equal(expected, await StoredIsActiveAsync(location.Id));
    }

    [Fact]
    public async Task Update_ActivatesInactiveLocation()
    {
        var location = await SeedLocationAsync();
        location.Deactivate();
        await Context.SaveChangesAsync();
        var handler = new UpdateLocationCommandHandler(
            new LocationsQueries(Context),
            new LocationsRepository(Context),
            new LocationTypeQueries(Context));

        await handler.Handle(Command(location, true), CancellationToken.None);

        Assert.True(await StoredIsActiveAsync(location.Id));
    }

    private static UpdateLocationCommand Command(Location location, bool? isActive) => new()
    {
        LocationId = location.Id.Value,
        Name = location.Name,
        LocationTypeId = location.LocationTypeId.Value,
        Latitude = location.Latitude,
        Longitude = location.Longitude,
        IsActive = isActive
    };

    private Task<bool> StoredIsActiveAsync(LocationId id) =>
        Context.Locations.AsNoTracking().Where(l => l.Id == id).Select(l => l.IsActive).SingleAsync();
}
