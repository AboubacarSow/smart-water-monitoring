using SmartWater.Application.Valves.Get;
using SmartWater.Application.Valves.GetByDevice;
using SmartWater.Application.Valves.GetByDeviceZone;
using SmartWater.Domain.Entities;
using SmartWater.Tests.Infrastructure;

namespace SmartWater.Tests.Application.Valves.Get;

public sealed class ValveGetHandlerTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetValve_ReturnsValveAndItsDeviceAndZoneIdentifiers()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var (device, zone, valve) = CreateGraph(
            database.DbContext,
            "device-1",
            "zone-1");

        var result = await new GetValveHandler(database.DbContext)
            .Handle(new GetValveQuery(valve.Id), CancellationToken.None);

        Assert.Equal(GetValveStatus.Found, result.Status);
        Assert.NotNull(result.Valve);
        Assert.Equal(valve.Id, result.Valve.Id);
        Assert.Equal(device.HardwareId, result.Valve.DeviceHardwareId);
        Assert.Equal(zone.HardwareZoneId, result.Valve.ZoneHardwareId);
        Assert.Equal(zone.Name, result.Valve.ZoneName);
    }

    [Fact]
    public async Task GetValve_ReturnsNotFoundForUnknownValveId()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var result = await new GetValveHandler(database.DbContext)
            .Handle(new GetValveQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(GetValveStatus.NotFound, result.Status);
        Assert.Null(result.Valve);
    }

    [Fact]
    public async Task GetValvesByDevice_ReturnsOnlyValvesForRequestedDevice()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var (device, _, _) = CreateGraph(
            database.DbContext,
            "device-1",
            "zone-1");
        AddZone(database.DbContext, device, "zone-2");
        CreateGraph(database.DbContext, "device-2", "zone-1");

        var result = await new GetValvesByDeviceHandler(database.DbContext)
            .Handle(
                new GetValvesByDeviceQuery(device.HardwareId),
                CancellationToken.None);

        Assert.Equal(GetValvesByDeviceStatus.Found, result.Status);
        Assert.Equal(
            new[] { "zone-1", "zone-2" },
            result.Valves.Select(x => x.ZoneHardwareId).ToArray());
    }

    [Fact]
    public async Task GetValvesByDevice_ReturnsNotFoundForUnknownDevice()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var result = await new GetValvesByDeviceHandler(database.DbContext)
            .Handle(
                new GetValvesByDeviceQuery("missing-device"),
                CancellationToken.None);

        Assert.Equal(GetValvesByDeviceStatus.DeviceNotFound, result.Status);
        Assert.Empty(result.Valves);
    }

    [Fact]
    public async Task GetValveByDeviceZoneRequiresZoneToBelongToRequestedDevice()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var (device, zone, valve) = CreateGraph(
            database.DbContext,
            "device-1",
            "zone-1");
        CreateGraph(database.DbContext, "device-2", "zone-1");

        var result = await new GetValveByDeviceZoneHandler(database.DbContext)
            .Handle(
                new GetValveByDeviceZoneQuery(
                    device.HardwareId,
                    zone.HardwareZoneId),
                CancellationToken.None);

        Assert.Equal(GetValveByDeviceZoneStatus.Found, result.Status);
        Assert.NotNull(result.Valve);
        Assert.Equal(valve.Id, result.Valve.Id);
    }

    [Fact]
    public async Task GetValveByDeviceZoneReturnsNotFoundForUnknownZone()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var (device, _, _) = CreateGraph(
            database.DbContext,
            "device-1",
            "zone-1");

        var result = await new GetValveByDeviceZoneHandler(database.DbContext)
            .Handle(
                new GetValveByDeviceZoneQuery(
                    device.HardwareId,
                    "missing-zone"),
                CancellationToken.None);

        Assert.Equal(GetValveByDeviceZoneStatus.ZoneNotFound, result.Status);
        Assert.Null(result.Valve);
    }

    private static (Device Device, Zone Zone, Valve Valve) CreateGraph(
        TestApplicationDbContext context,
        string deviceHardwareId,
        string zoneHardwareId)
    {
        var device = Device.Register(
            deviceHardwareId,
            "Test Device",
            Now.AddDays(-1));
        var zone = Zone.Register(
            device.Id,
            zoneHardwareId,
            "Test Zone",
            Now.AddDays(-1));
        var valve = Valve.Register(zone.Id, Now.AddDays(-1));

        context.Devices.Add(device);
        context.Zones.Add(zone);
        context.Valves.Add(valve);
        context.SaveChanges();

        return (device, zone, valve);
    }

    private static void AddZone(
        TestApplicationDbContext context,
        Device device,
        string hardwareZoneId)
    {
        var zone = Zone.Register(
            device.Id,
            hardwareZoneId,
            "Test Zone",
            Now.AddDays(-1));
        var valve = Valve.Register(zone.Id, Now.AddDays(-1));

        context.Zones.Add(zone);
        context.Valves.Add(valve);
        context.SaveChanges();
    }
}
