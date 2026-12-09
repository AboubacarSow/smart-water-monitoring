using Microsoft.EntityFrameworkCore;
using SmartWater.Application.Telemetry.Recording;
using SmartWater.Domain.Entities;
using SmartWater.Tests.Infrastructure;
using SmartWater.Application.Abstractions.Dashboard;
using Moq;

namespace SmartWater.Tests.Application;

public sealed class RecordTelemetryHandlerTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 11, 24, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_WhenDeviceAndZoneExist_RecordsMeasurement()
    {
        
        var sqlDatabase= await SqliteTestDatabase.CreateAsync();

        var device = Device.Register(
            "ESP32-001",
            "Water Monitor",
            Now);

        var zone = Zone.Register(
            device.Id,
            "zone-1",
            "Garden",
            Now);

        sqlDatabase.DbContext.Devices.Add(device);
        sqlDatabase.DbContext.Zones.Add(zone);
        await sqlDatabase.DbContext.SaveChangesAsync();

        var eventPublisherMock = new Mock<IDashboardEventPublisher>();

        var handler = new RecordTelemetryCommandHandler(sqlDatabase.DbContext, eventPublisherMock.Object);

        var command = CreateCommand();

        var result = await handler.Handle(
            command,
            CancellationToken.None);

        Assert.Equal(TelemetryRecordingStatus.Recorded, result.Status);
        Assert.Equal(command.MessageId, result.MeasurementId);

        var measurement = await sqlDatabase.DbContext.FlowMeasurements
            .SingleAsync();

        Assert.Equal(command.MessageId, measurement.MessageId);
        Assert.Equal(device.Id, measurement.DeviceId);
        Assert.Equal(zone.Id, measurement.ZoneId);
        Assert.Equal(12.5, measurement.FlowRateLitersPerMinute);
        Assert.Equal(145.8, measurement.TotalVolumeLiters);
        Assert.Equal(command.MeasuredAt, measurement.MeasuredAt);
    }

    [Fact]
    public async Task Handle_WhenMessageWasAlreadyProcessed_ReturnsDuplicate()
    {
        var sqlDatabase = await SqliteTestDatabase.CreateAsync();

        var device = Device.Register(
            "ESP32-001",
            "Water Monitor",
            Now);

        var zone = Zone.Register(
            device.Id,
            "zone-1",
            "Garden",
            Now);

        sqlDatabase.DbContext.Devices.Add(device);
        sqlDatabase.DbContext.Zones.Add(zone);
        await sqlDatabase.DbContext.SaveChangesAsync();

        var eventPublisherMock = new Mock<IDashboardEventPublisher>();
        var handler = new RecordTelemetryCommandHandler(sqlDatabase.DbContext, eventPublisherMock.Object);
        var command = CreateCommand();

        var firstResult = await handler.Handle(
            command,
            CancellationToken.None);

        var secondResult = await handler.Handle(
            command,
            CancellationToken.None);

        Assert.Equal(TelemetryRecordingStatus.Recorded, firstResult.Status);
        Assert.Equal(TelemetryRecordingStatus.Duplicate, secondResult.Status);

        Assert.Equal(
            1,
            await sqlDatabase.DbContext.FlowMeasurements.CountAsync());
    }

    [Fact]
    public async Task Handle_WhenDeviceDoesNotExist_ReturnsDeviceNotRegistered()
    {
        var sqlDatabase = await SqliteTestDatabase.CreateAsync();
        var eventPublisherMock = new Mock<IDashboardEventPublisher>();
        var handler = new RecordTelemetryCommandHandler(sqlDatabase.DbContext,eventPublisherMock.Object);

        var result = await handler.Handle(
            CreateCommand(),
            CancellationToken.None);

        Assert.Equal(
            TelemetryRecordingStatus.DeviceNotRegistered,
            result.Status);

        Assert.Empty(await sqlDatabase.DbContext.FlowMeasurements.ToListAsync());
    }

    [Fact]
    public async Task Handle_WhenZoneDoesNotExist_ReturnsZoneNotRegistered()
    {
        var sqlDatabase = await SqliteTestDatabase.CreateAsync();
        var eventPublisherMock = new Mock<IDashboardEventPublisher>();
        var handler = new RecordTelemetryCommandHandler(sqlDatabase.DbContext, eventPublisherMock.Object);


        var device = Device.Register(
            "ESP32-001",
            "Water Monitor",
            Now);
        sqlDatabase.DbContext.Devices.Add(device);
        await sqlDatabase.DbContext.SaveChangesAsync();
        var result = await handler.Handle(
            CreateCommand(),
            CancellationToken.None);

        Assert.Equal(
            TelemetryRecordingStatus.ZoneNotRegistered,
            result.Status);

        Assert.Empty(await sqlDatabase.DbContext.FlowMeasurements.ToListAsync());
    }

    [Fact]
    public async Task Handle_WhenZoneBelongsToAnotherDevice_ReturnsZoneNotRegistered()
    {
        var sqlDatabase = await SqliteTestDatabase.CreateAsync();
        var eventPublisherMock = new Mock<IDashboardEventPublisher>();
        var handler = new RecordTelemetryCommandHandler(sqlDatabase.DbContext, eventPublisherMock.Object);

        var firstDevice = Device.Register(
            "ESP32-001",
            "Water Monitor",
            Now);

        sqlDatabase.DbContext.Devices.Add(firstDevice);
        await sqlDatabase.DbContext.SaveChangesAsync();

        var result = await handler.Handle(
            CreateCommand(),
            CancellationToken.None);

        Assert.Equal(
            TelemetryRecordingStatus.ZoneNotRegistered,
            result.Status);

        Assert.Empty(await sqlDatabase.DbContext.FlowMeasurements.ToListAsync());
    }

    

    private static RecordTelemetryCommand CreateCommand(
        string deviceHardwareId = "ESP32-001",
        string zoneHardwareId = "zone-1")
    {
        return new RecordTelemetryCommand(
            Guid.NewGuid(),
            deviceHardwareId,
            zoneHardwareId,
            12.5,
            145.8,
            Now);
    }
}