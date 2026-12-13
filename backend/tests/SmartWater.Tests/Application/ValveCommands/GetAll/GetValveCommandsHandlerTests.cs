using SmartWater.Application.ValveCommands.GetAllByDevice;
using SmartWater.Application.ValveCommands.GetAllByDeviceZone;
using SmartWater.Domain.Entities;
using SmartWater.Domain.Enums;
using SmartWater.Tests.Infrastructure;

namespace SmartWater.Tests.Application.ValveCommands.GetAll;

public sealed class GetValveCommandsHandlerTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetAllByDevice_ReturnsCommandsFromAllDeviceZonesNewestFirstAndHonorsLimit()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var (device, _, firstValve) =
            CreateGraph(database.DbContext, "device-1", "zone-1");
        var (secondZone, secondValve) =
            AddZone(database.DbContext, device, "zone-2");
        var (_, _, otherDeviceValve) =
            CreateGraph(database.DbContext, "device-2", "zone-1");

        var olderCommand = CreateValveCommand(firstValve, Now);
        var newerCommand = CreateValveCommand(secondValve, Now.AddMinutes(1));
        var otherDeviceCommand = CreateValveCommand(
            otherDeviceValve,
            Now.AddMinutes(2));
        database.DbContext.ValveCommands.AddRange(
            olderCommand,
            newerCommand,
            otherDeviceCommand);
        await database.DbContext.SaveChangesAsync();

        var handler = new GetAllByDeviceHandler(database.DbContext);
        var results = await handler.Handle(
            new GetAllByDeviceQuery(device.HardwareId, Limit: 1),
            CancellationToken.None);

        var result = Assert.Single(results);
        Assert.Equal(newerCommand.Id, result.Id);
        Assert.Equal(device.HardwareId, result.DeviceHardwareId);
        Assert.Equal(secondZone.HardwareZoneId, result.ZoneHardwareId);
    }

    [Fact]
    public async Task GetAllByDeviceZone_FiltersByBothDeviceAndZoneHardwareIds()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var (device, _, matchingValve) =
            CreateGraph(database.DbContext, "device-1", "zone-1");
        var (_, otherZoneValve) =
            AddZone(database.DbContext, device, "zone-2");
        var (_, _, otherDeviceValve) =
            CreateGraph(database.DbContext, "device-2", "zone-1");

        var matchingCommand = CreateValveCommand(matchingValve, Now);
        database.DbContext.ValveCommands.AddRange(
            matchingCommand,
            CreateValveCommand(otherZoneValve, Now.AddMinutes(1)),
            CreateValveCommand(otherDeviceValve, Now.AddMinutes(2)));
        await database.DbContext.SaveChangesAsync();

        var handler = new GetAllByDeviceZoneHandler(database.DbContext);
        var results = await handler.Handle(
            new GetAllByDeviceZoneQuery(
                device.HardwareId,
                "zone-1"),
            CancellationToken.None);

        var result = Assert.Single(results);
        Assert.Equal(matchingCommand.Id, result.Id);
        Assert.Equal(device.HardwareId, result.DeviceHardwareId);
        Assert.Equal("zone-1", result.ZoneHardwareId);
    }

    private static (Device Device, Zone Zone, Valve Valve) CreateGraph(
        TestApplicationDbContext context,
        string hardwareId,
        string hardwareZoneId)
    {
        var device = Device.Register(
            hardwareId,
            "Test Device",
            Now.AddDays(-1));
        var zone = Zone.Register(
            device.Id,
            hardwareZoneId,
            "Test Zone",
            Now.AddDays(-1));
        var valve = Valve.Register(zone.Id, Now.AddDays(-1));

        context.Devices.Add(device);
        context.Zones.Add(zone);
        context.Valves.Add(valve);
        context.SaveChanges();

        return (device, zone, valve);
    }

    private static (Zone Zone, Valve Valve) AddZone(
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

        return (zone, valve);
    }

    private static ValveCommand CreateValveCommand(
        Valve valve,
        DateTimeOffset createdAt) =>
        ValveCommand.Create(
            valve.Id,
            ValveState.Open,
            createdAt,
            createdAt.AddMinutes(5));
}
