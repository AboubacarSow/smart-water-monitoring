using SmartWater.Application.Devices.GetAll;
using SmartWater.Domain.Entities;
using SmartWater.Tests.Infrastructure;

namespace SmartWater.Tests.Application.Devices.GetAll;

public sealed class GetAllDevicesHandlerTests
{
    private static readonly DateTimeOffset Start =
        new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_ReturnsDevicesOrderedByNameWithZoneCounts()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var zulu = Device.Register("device-z", "Zulu", Start);
        var alpha = Device.Register("device-a", "Alpha", Start);
        var zone1 = Zone.Register(alpha.Id, "zone-1", "Garden", Start);
        var zone2 = Zone.Register(alpha.Id, "zone-2", "Kitchen", Start);
        var zone3 = Zone.Register(zulu.Id, "zone-3", "Yard", Start);
        database.DbContext.Devices.AddRange(zulu, alpha);
        database.DbContext.Zones.AddRange(zone1, zone2, zone3);
        await database.DbContext.SaveChangesAsync();

        var result = await new GetAllDevicesHandler(database.DbContext)
            .Handle(new GetAllDevicesQuery(), CancellationToken.None);

        Assert.Equal(new[] { "Alpha", "Zulu" }, result.Select(x => x.Name));
        Assert.Equal(new[] { 2, 1 }, result.Select(x => x.ZoneCount));
    }
}
