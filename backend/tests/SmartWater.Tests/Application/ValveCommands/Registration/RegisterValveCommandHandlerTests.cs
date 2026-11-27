using SmartWater.Application.ValveCommands.Registration;
using SmartWater.Domain.Entities;
using SmartWater.Domain.Enums;
using SmartWater.Tests.Infrastructure;

namespace SmartWater.Tests.Application.ValveCommands.Registration;

public class RegisterValveCommandHandlerTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 11, 24, 12, 0, 0, TimeSpan.Zero);

    // ──────────────────────────────────────────────
    //  Registered – happy path
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldReturnRegistered_WhenAllEntitiesExistAndZoneIsEnabled()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var (device, zone, valve) =
            CreateFullGraph(database.DbContext);

        var handler = CreateHandler(database.DbContext);

        var request = CreateCommand(
            deviceHardwareId: device.HardwareId,
            zoneHardwareId: zone.HardwareZoneId,
            targetState: ValveState.Closed,
            expiresAt: Now.AddMinutes(2));

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RegisterValveCommandStatus.Registerd,
            result.Status);

        Assert.NotNull(result.CommandId);
        Assert.NotEqual(Guid.Empty, result.CommandId!.Value);

        var valveCommand = Assert.Single(
            database.DbContext.ValveCommands);

        Assert.Equal(result.CommandId, valveCommand.Id);
        Assert.Equal(valve.Id, valveCommand.ValveId);
        Assert.Equal(ValveState.Closed, valveCommand.TargetState);
        Assert.Equal(ValveCommandStatus.Pending, valveCommand.Status);
        Assert.Equal(Now, valveCommand.CreatedAt);
        Assert.Equal(Now.AddMinutes(2), valveCommand.ExpiresAt);
    }

    [Fact]
    public async Task Handle_ShouldReturnRegistered_WithOpenTargetState()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var (device, zone, _) =
            CreateFullGraph(database.DbContext);

        var handler = CreateHandler(database.DbContext);

        var request = CreateCommand(
            deviceHardwareId: device.HardwareId,
            zoneHardwareId: zone.HardwareZoneId,
            targetState: ValveState.Open,
            expiresAt: Now.AddMinutes(5));

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RegisterValveCommandStatus.Registerd,
            result.Status);

        var valveCommand = Assert.Single(
            database.DbContext.ValveCommands);

        Assert.Equal(ValveState.Open, valveCommand.TargetState);
    }

    // ──────────────────────────────────────────────
    //  InvalidExpiration
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldReturnInvalidExpiration_WhenExpiresAtIsInThePast()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        CreateFullGraph(database.DbContext);

        var handler = CreateHandler(database.DbContext);

        var request = CreateCommand(
            expiresAt: Now.AddMinutes(-1));

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RegisterValveCommandStatus.InvalidExpiration,
            result.Status);

        Assert.Null(result.CommandId);
        Assert.Empty(database.DbContext.ValveCommands);
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidExpiration_WhenExpiresAtEqualsNow()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        CreateFullGraph(database.DbContext);

        var handler = CreateHandler(database.DbContext);

        var request = CreateCommand(expiresAt: Now);

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RegisterValveCommandStatus.InvalidExpiration,
            result.Status);

        Assert.Null(result.CommandId);
        Assert.Empty(database.DbContext.ValveCommands);
    }

    // ──────────────────────────────────────────────
    //  DeviceNotFound
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldReturnDeviceNotFound_WhenDeviceDoesNotExist()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var handler = CreateHandler(database.DbContext);

        var request = CreateCommand(
            deviceHardwareId: "nonexistent-device",
            expiresAt: Now.AddMinutes(2));

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RegisterValveCommandStatus.DeviceNotFound,
            result.Status);

        Assert.Null(result.CommandId);
        Assert.Empty(database.DbContext.ValveCommands);
    }

    // ──────────────────────────────────────────────
    //  ZoneNotFound
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldReturnZoneNotFound_WhenZoneDoesNotExist()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var device = CreateRegisteredDevice(
            database.DbContext, "device123");

        var handler = CreateHandler(database.DbContext);

        var request = CreateCommand(
            deviceHardwareId: device.HardwareId,
            zoneHardwareId: "nonexistent-zone",
            expiresAt: Now.AddMinutes(2));

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RegisterValveCommandStatus.ZoneNotFound,
            result.Status);

        Assert.Null(result.CommandId);
    }

    [Fact]
    public async Task Handle_ShouldReturnZoneNotFound_WhenZoneBelongsToAnotherDevice()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var device1 = CreateRegisteredDevice(
            database.DbContext, "device-1");

        var device2 = CreateRegisteredDevice(
            database.DbContext, "device-2");

        // Zone belongs to device1.
        var zone = Zone.Register(
            device1.Id, "zone-1", "Main Zone", Now.AddDays(-1));

        database.DbContext.Zones.Add(zone);
        database.DbContext.SaveChanges();

        var handler = CreateHandler(database.DbContext);

        // Request references device2 but zone-1 belongs to device1.
        var request = CreateCommand(
            deviceHardwareId: device2.HardwareId,
            zoneHardwareId: zone.HardwareZoneId,
            expiresAt: Now.AddMinutes(2));

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RegisterValveCommandStatus.ZoneNotFound,
            result.Status);
    }

    // ──────────────────────────────────────────────
    //  ZoneDisabled
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldReturnZoneDisabled_WhenZoneIsNotEnabled()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var (device, zone, _) =
            CreateFullGraph(database.DbContext);

        zone.Disable();
        await database.DbContext.SaveChangesAsync();

        var handler = CreateHandler(database.DbContext);

        var request = CreateCommand(
            deviceHardwareId: device.HardwareId,
            zoneHardwareId: zone.HardwareZoneId,
            expiresAt: Now.AddMinutes(2));

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RegisterValveCommandStatus.ZoneDisabled,
            result.Status);

        Assert.Null(result.CommandId);
        Assert.Empty(database.DbContext.ValveCommands);
    }

    // ──────────────────────────────────────────────
    //  ValveNotFound
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldReturnValveNotFound_WhenNoValveExistsForZone()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var device = CreateRegisteredDevice(
            database.DbContext, "device123");

        // Zone exists but has no valve.
        var zone = Zone.Register(
            device.Id, "zone-1", "Main Zone", Now.AddDays(-1));

        database.DbContext.Zones.Add(zone);
        database.DbContext.SaveChanges();

        var handler = CreateHandler(database.DbContext);

        var request = CreateCommand(
            deviceHardwareId: device.HardwareId,
            zoneHardwareId: zone.HardwareZoneId,
            expiresAt: Now.AddMinutes(2));

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RegisterValveCommandStatus.ValveNotFound,
            result.Status);

        Assert.Null(result.CommandId);
        Assert.Empty(database.DbContext.ValveCommands);
    }

    // ──────────────────────────────────────────────
    //  Multiple commands can be registered for the same valve
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldAllowMultipleCommands_ForTheSameValve()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var (device, zone, _) =
            CreateFullGraph(database.DbContext);

        var handler = CreateHandler(database.DbContext);

        var first = CreateCommand(
            deviceHardwareId: device.HardwareId,
            zoneHardwareId: zone.HardwareZoneId,
            targetState: ValveState.Open,
            expiresAt: Now.AddMinutes(2));

        var second = CreateCommand(
            deviceHardwareId: device.HardwareId,
            zoneHardwareId: zone.HardwareZoneId,
            targetState: ValveState.Closed,
            expiresAt: Now.AddMinutes(5));

        var firstResult = await handler.Handle(
            first, CancellationToken.None);

        var secondResult = await handler.Handle(
            second, CancellationToken.None);

        Assert.Equal(
            RegisterValveCommandStatus.Registerd,
            firstResult.Status);

        Assert.Equal(
            RegisterValveCommandStatus.Registerd,
            secondResult.Status);

        Assert.NotEqual(firstResult.CommandId, secondResult.CommandId);
        Assert.Equal(2, database.DbContext.ValveCommands.Count());
    }

    // ──────────────────────────────────────────────
    //  Helpers
    // ──────────────────────────────────────────────

    private static RegisterValveCommandHandler CreateHandler(
        TestApplicationDbContext context)
    {
        return new RegisterValveCommandHandler(
            context,
            new FixedTimeProvider(Now));
    }

    private static Device CreateRegisteredDevice(
        TestApplicationDbContext context,
        string hardwareId)
    {
        var device = Device.Register(
            hardwareId,
            "Test Device",
            Now.AddDays(-1));

        context.Devices.Add(device);
        context.SaveChanges();

        return device;
    }

    /// <summary>
    /// Creates a full entity graph: Device → Zone → Valve
    /// wired so that zone.DeviceId == device.Id.
    /// </summary>
    private static (Device Device, Zone Zone, Valve Valve)
        CreateFullGraph(
            TestApplicationDbContext context,
            string hardwareId = "device123",
            string zoneHardwareId = "zone-1")
    {
        var device = Device.Register(
            hardwareId,
            "Test Device",
            Now.AddDays(-1));

        context.Devices.Add(device);
        context.SaveChanges();

        var zone = Zone.Register(
            device.Id,
            zoneHardwareId,
            "Main Zone",
            Now.AddDays(-1));

        context.Zones.Add(zone);

        var valve = Valve.Register(zone.Id, Now.AddDays(-1));
        context.Valves.Add(valve);

        context.SaveChanges();

        return (device, zone, valve);
    }

    private static RegisterValveCommandCommand CreateCommand(
        string deviceHardwareId = "device123",
        string zoneHardwareId = "zone-1",
        ValveState targetState = ValveState.Closed,
        DateTimeOffset? expiresAt = null)
    {
        return new RegisterValveCommandCommand(
            DeviceHardwareId: deviceHardwareId,
            ZoneHardwareId: zoneHardwareId,
            TargetState: targetState,
            ExpiresAt: expiresAt ?? Now.AddMinutes(2));
    }
}
