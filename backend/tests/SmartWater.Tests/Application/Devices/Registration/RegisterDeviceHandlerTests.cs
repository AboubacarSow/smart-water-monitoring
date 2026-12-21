using SmartWater.Application.Devices.Registration;
using SmartWater.Domain.Enums;
using SmartWater.Tests.Infrastructure;

namespace SmartWater.Tests.Application.Devices.Registration;

public sealed class RegisterDeviceHandlerTests
{
    [Fact]
    public async Task Handle_FirstRegistration_CreatesDeviceZonesAndValves()
    {
        // Arrange
        var now = new DateTimeOffset(
            2026, 11, 24, 12, 0, 0, TimeSpan.Zero);

        await using var database =
            await SqliteTestDatabase.CreateAsync();

        var handler = new RegisterDeviceCommandHandler(
            database.DbContext,
            new FixedTimeProvider(now));

        var command = new RegisterDeviceCommand(
            HardwareId: "ESP32-001",
            Name: "Main Controller",
            FirmwareVersion: "1.0.0",
            Zones:
            [
                new RegisterZoneCommand("ZONE-01", "Garden"),
                new RegisterZoneCommand("ZONE-02", "Kitchen")
            ]);

        // Act
        var result = await handler.Handle(
            command,
            CancellationToken.None);

        // Assert
        Assert.NotEqual(Guid.Empty, result.Id);
        Assert.Equal("ESP32-001", result.HardwareId);
        Assert.Equal(2, result.Zones.Count);

        var device = database.DbContext.Devices.Single();
        Assert.Equal(DeviceStatus.Offline, device.Status);
        Assert.Null(device.LastSeenAt);
        Assert.Null(device.LastAvailabilityReportedAt);
        Assert.Equal("1.0.0", device.FirmwareVersion);

        Assert.Equal(1, database.DbContext.Devices.Count());
        Assert.Equal(2, database.DbContext.Zones.Count());
        Assert.Equal(2, database.DbContext.Valves.Count());

        Assert.Contains(
            result.Zones,
            z => z.HardwareZoneId == "ZONE-01");

        Assert.Contains(
            result.Zones,
            z => z.HardwareZoneId == "ZONE-02");
    }

    [Fact]
    public async Task Handle_RepeatedRegistration_ReusesExistingEntities()
    {
        // Arrange
        var now = new DateTimeOffset(
            2026, 11, 24, 12, 0, 0, TimeSpan.Zero);

        await using var database =
            await SqliteTestDatabase.CreateAsync();

        var handler = new RegisterDeviceCommandHandler(
            database.DbContext,
            new FixedTimeProvider(now));

        var command = new RegisterDeviceCommand(
            "ESP32-001",
            "Main Controller",
            "1.0.0",
            [
                new RegisterZoneCommand("ZONE-01", "Garden"),
                new RegisterZoneCommand("ZONE-02", "Kitchen")
            ]);

        // Act
        var firstResult = await handler.Handle(
            command,
            CancellationToken.None);

        var secondResult = await handler.Handle(
            command,
            CancellationToken.None);

        // Assert
        Assert.Equal(firstResult.Id, secondResult.Id);

        Assert.Equal(1, database.DbContext.Devices.Count());
        Assert.Equal(2, database.DbContext.Zones.Count());
        Assert.Equal(2, database.DbContext.Valves.Count());

        Assert.Equal(
            firstResult.Zones.Select(z => z.Id).OrderBy(id => id),
            secondResult.Zones.Select(z => z.Id).OrderBy(id => id));
    }

    [Fact]
    public async Task Handle_ExistingDevice_UpdatesDeviceAndZoneInformation()
    {
        // Arrange
        var now = new DateTimeOffset(
            2026, 11, 24, 12, 0, 0, TimeSpan.Zero);

        await using var database =
            await SqliteTestDatabase.CreateAsync();

        var handler = new RegisterDeviceCommandHandler(
            database.DbContext,
            new FixedTimeProvider(now));

        var initialCommand = new RegisterDeviceCommand(
            "ESP32-001",
            "Old Controller Name",
            "1.0.0",
            [
                new RegisterZoneCommand("ZONE-01", "Old Garden Name")
            ]);

        await handler.Handle(initialCommand, CancellationToken.None);

        var updatedCommand = new RegisterDeviceCommand(
            "ESP32-001",
            "Updated Controller",
            "2.0.0",
            [
                new RegisterZoneCommand("ZONE-01", "Updated Garden")
            ]);

        // Act
        var result = await handler.Handle(
            updatedCommand,
            CancellationToken.None);

        // Assert
        Assert.Equal("Updated Controller", result.Name);

        var device = database.DbContext.Devices.Single();

        Assert.Equal("2.0.0", device.FirmwareVersion);
        Assert.Equal(DeviceStatus.Offline, device.Status);
        Assert.Null(device.LastSeenAt);
        Assert.Null(device.LastAvailabilityReportedAt);

        var zone = database.DbContext.Zones.Single();

        Assert.Equal("Updated Garden", zone.Name);

        Assert.Equal(1, database.DbContext.Devices.Count());
        Assert.Equal(1, database.DbContext.Zones.Count());
        Assert.Equal(1, database.DbContext.Valves.Count());
    }

    [Fact]
    public async Task Handle_ExistingOnlineDevice_PreservesConnectivityTimestamps()
    {
        var registrationTime = new DateTimeOffset(
            2026, 11, 24, 12, 0, 0, TimeSpan.Zero);
        var seenAt = registrationTime.AddMinutes(-5);

        await using var database =
            await SqliteTestDatabase.CreateAsync();

        var handler = new RegisterDeviceCommandHandler(
            database.DbContext,
            new FixedTimeProvider(registrationTime));

        var initialCommand = new RegisterDeviceCommand(
            "ESP32-001",
            "Main Controller",
            "1.0.0",
            []);

        await handler.Handle(initialCommand, CancellationToken.None);

        var device = database.DbContext.Devices.Single();
        device.MarkSeen(seenAt, "1.0.0");
        await database.DbContext.SaveChangesAsync();

        var updatedCommand = new RegisterDeviceCommand(
            "ESP32-001",
            "Updated Controller",
            "2.0.0",
            []);

        var result = await handler.Handle(
            updatedCommand,
            CancellationToken.None);

        Assert.Equal("Updated Controller", result.Name);
        Assert.Equal(DeviceStatus.Online, device.Status);
        Assert.Equal(seenAt, device.LastSeenAt);
        Assert.Equal(seenAt, device.LastAvailabilityReportedAt);
        Assert.Equal("2.0.0", device.FirmwareVersion);
        Assert.Empty(database.DbContext.ProcessedMessages);
    }

    [Fact]
    public async Task Handle_RegistrationWithoutFirmwareVersion_PreservesExistingFirmware()
    {
        var now = new DateTimeOffset(
            2026, 11, 24, 12, 0, 0, TimeSpan.Zero);

        await using var database =
            await SqliteTestDatabase.CreateAsync();

        var handler = new RegisterDeviceCommandHandler(
            database.DbContext,
            new FixedTimeProvider(now));

        await handler.Handle(
            new RegisterDeviceCommand(
                "ESP32-001",
                "Main Controller",
                "1.0.0",
                []),
            CancellationToken.None);

        await handler.Handle(
            new RegisterDeviceCommand(
                "ESP32-001",
                "Main Controller",
                null,
                []),
            CancellationToken.None);

        var device = database.DbContext.Devices.Single();

        Assert.Equal("1.0.0", device.FirmwareVersion);
        Assert.Equal(DeviceStatus.Offline, device.Status);
        Assert.Null(device.LastSeenAt);
        Assert.Null(device.LastAvailabilityReportedAt);
    }
        
    [Fact]
    public async Task Handle_ExistingDeviceWithNewZone_AddsZoneAndValve()
    {
        // Arrange
        var now = new DateTimeOffset(
            2026, 11, 24, 12, 0, 0, TimeSpan.Zero);

        await using var database =
            await SqliteTestDatabase.CreateAsync();

        var handler = new RegisterDeviceCommandHandler(
            database.DbContext,
            new FixedTimeProvider(now));

        var initialCommand = new RegisterDeviceCommand(
            "ESP32-001",
            "Main Controller",
            "1.0.0",
            [
                new RegisterZoneCommand("ZONE-01", "Garden")
            ]);

        var initialResult = await handler.Handle(
            initialCommand,
            CancellationToken.None);

        var updatedCommand = new RegisterDeviceCommand(
            "ESP32-001",
            "Main Controller",
            "1.0.0",
            [
                new RegisterZoneCommand("ZONE-01", "Garden"),
                new RegisterZoneCommand("ZONE-02", "Kitchen")
            ]);

        // Act
        var result = await handler.Handle(
            updatedCommand,
            CancellationToken.None);

        // Assert
        Assert.Equal(initialResult.Id, result.Id);
        Assert.Equal(2, result.Zones.Count);

        Assert.Equal(1, database.DbContext.Devices.Count());
        Assert.Equal(2, database.DbContext.Zones.Count());
        Assert.Equal(2, database.DbContext.Valves.Count());

        Assert.Contains(
            result.Zones,
            zone => zone.HardwareZoneId == "ZONE-02");
    }
}