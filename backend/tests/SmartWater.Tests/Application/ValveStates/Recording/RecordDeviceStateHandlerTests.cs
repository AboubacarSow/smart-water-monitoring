using Microsoft.EntityFrameworkCore;
using Moq;
using SmartWater.Application.Abstractions.Dashboard;
using SmartWater.Application.Dashboard.Events;
using SmartWater.Application.Models;
using SmartWater.Application.ValveStates.Recording;
using SmartWater.Domain.Entities;
using SmartWater.Domain.Enums;
using SmartWater.Tests.Infrastructure;

namespace SmartWater.Tests.Application.ValveStates.Recording;
public sealed class RecordDeviceStateHandlerTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 11, 24, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_WhenDeviceZoneAndValveExist_RecordsState()
    {
        var sqlDatabase = await SqliteTestDatabase.CreateAsync();
        var (device, zone, valve) = await CreateRegisteredValveAsync(sqlDatabase);
        var dashboardEventPublisher = CreateDashboardEventPublisher();

        var handler = new RecordDeviceStateHandler(
            sqlDatabase.DbContext,
            new TestDatabaseExceptionClassifier(),
            dashboardEventPublisher.Object,
            new FixedTimeProvider(Now));
        var command = CreateCommand();

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.Equal(DeviceStateRecordingStatus.Recorded, result.Status);

        var updatedValve = await sqlDatabase.DbContext.Valves
            .SingleAsync(x => x.Id == valve.Id);

        Assert.Equal(ValveState.Open, updatedValve.ReportedState);
        Assert.Equal(Now, updatedValve.LastReportedAt);
        Assert.Equal(Now, updatedValve.LastStateChangedAt);

        var receipt = await sqlDatabase.DbContext.ProcessedMessages
            .Where(x => x.MessageType == ProcessedMessageTypes.DeviceState)
            .SingleAsync();

        Assert.Equal(command.MessageId, receipt.MessageId);
        Assert.Equal(device.Id, receipt.DeviceId);
        Assert.Equal(zone.Id, receipt.ZoneId);

        dashboardEventPublisher.Verify(
            publisher => publisher.PublishValveStateRecordedAsync(
                It.Is<ValveStateRecordedEvent>(notification =>
                    notification.DeviceHardwareId == command.DeviceHardwareId &&
                    notification.ZoneHardwareId == command.ZoneHardwareId &&
                    notification.ReportedState == command.ReportedState &&
                    notification.ReportedAt == command.ReportedAt),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_WhenMessageWasAlreadyProcessed_ReturnsDuplicate()
    {
        var sqlDatabase = await SqliteTestDatabase.CreateAsync();
        var (_, _, valve) = await CreateRegisteredValveAsync(sqlDatabase);

        var handler = new RecordDeviceStateHandler(
            sqlDatabase.DbContext,
            new TestDatabaseExceptionClassifier(),
            CreateDashboardEventPublisher().Object,
            new FixedTimeProvider(Now));
        Guid messageId = Guid.NewGuid();
        var command = CreateCommand(messageId: messageId);

        var firstResult = await handler.Handle(command, CancellationToken.None);

        var secondResult = await handler.Handle(command, CancellationToken.None);

        Assert.Equal(DeviceStateRecordingStatus.Recorded, firstResult.Status);
       
        Assert.Equal(DeviceStateRecordingStatus.Duplicate, secondResult.Status);

        Assert.Equal(
            1,
            await sqlDatabase.DbContext.ProcessedMessages
            .Where(x => x.MessageType == ProcessedMessageTypes.DeviceState)
            .CountAsync());

        var updatedValve = await sqlDatabase.DbContext.Valves
            .SingleAsync(x => x.Id == valve.Id);

        Assert.Equal(ValveState.Open, updatedValve.ReportedState);
    }

    [Fact]
    public async Task Handle_WhenDeviceDoesNotExist_ReturnsDeviceNotRegistered()
    {
        var sqlDatabase = await SqliteTestDatabase.CreateAsync();
        var handler = new RecordDeviceStateHandler(
                sqlDatabase.DbContext,
                new TestDatabaseExceptionClassifier(),
                CreateDashboardEventPublisher().Object,
                new FixedTimeProvider(Now));

        var result = await handler.Handle(
            CreateCommand(),
            CancellationToken.None);

        Assert.Equal(
            DeviceStateRecordingStatus.DeviceNotRegistered,
            result.Status);

        Assert.Empty(await sqlDatabase.DbContext
        .ProcessedMessages
        .Where(x => x.MessageType == ProcessedMessageTypes.DeviceState)
        .ToListAsync());
    }

    [Fact]
    public async Task Handle_WhenZoneDoesNotExist_ReturnsZoneNotRegistered()
    {
        var sqlDatabase = await SqliteTestDatabase.CreateAsync();
        var device = Device.Register("ESP32-001", "Water Monitor", Now);

        sqlDatabase.DbContext.Devices.Add(device);
        await sqlDatabase.DbContext.SaveChangesAsync();

        var handler = new RecordDeviceStateHandler(
                sqlDatabase.DbContext,
                new TestDatabaseExceptionClassifier(),
                CreateDashboardEventPublisher().Object,
                new FixedTimeProvider(Now));

        var result = await handler.Handle(
            CreateCommand(),
            CancellationToken.None);

        Assert.Equal(
            DeviceStateRecordingStatus.ZoneNotRegistered,
            result.Status);

        Assert.Empty(await sqlDatabase.DbContext
        .ProcessedMessages
        .Where(x => x.MessageType ==ProcessedMessageTypes.DeviceState)
        .ToListAsync());
    }

    [Fact]
    public async Task Handle_WhenZoneBelongsToAnotherDevice_ReturnsZoneNotRegistered()
    {
        var sqlDatabase = await SqliteTestDatabase.CreateAsync();

        var firstDevice = Device.Register("ESP32-001", "Water Monitor", Now);
        var secondDevice = Device.Register("ESP32-002", "Other Monitor", Now);

        var zone = Zone.Register(
            secondDevice.Id,
            "zone-1",
            "Garden",
            Now);

        sqlDatabase.DbContext.Devices.AddRange(firstDevice, secondDevice);
        sqlDatabase.DbContext.Zones.Add(zone);
        await sqlDatabase.DbContext.SaveChangesAsync();

       var handler = new RecordDeviceStateHandler(
            sqlDatabase.DbContext,
            new TestDatabaseExceptionClassifier(),
            CreateDashboardEventPublisher().Object,
            new FixedTimeProvider(Now));

        var result = await handler.Handle(
            CreateCommand(),
            CancellationToken.None);

        Assert.Equal(
            DeviceStateRecordingStatus.ZoneNotRegistered,
            result.Status);

        Assert.Empty(await sqlDatabase.DbContext
        .ProcessedMessages
        .Where(x => x.MessageType ==ProcessedMessageTypes.DeviceState)
        .ToListAsync());
    }

    [Fact]
    public async Task Handle_WhenZoneHasNoValve_ReturnsValveNotRegistered()
    {
        var sqlDatabase = await SqliteTestDatabase.CreateAsync();

        var device = Device.Register("ESP32-001", "Water Monitor", Now);
        var zone = Zone.Register(device.Id, "zone-1", "Garden", Now);

        sqlDatabase.DbContext.Devices.Add(device);
        sqlDatabase.DbContext.Zones.Add(zone);
        await sqlDatabase.DbContext.SaveChangesAsync();

        var handler = new RecordDeviceStateHandler(
            sqlDatabase.DbContext,
            new TestDatabaseExceptionClassifier(),
            CreateDashboardEventPublisher().Object,
            new FixedTimeProvider(Now));

        var result = await handler.Handle(
            CreateCommand(),
            CancellationToken.None);

        Assert.Equal(
            DeviceStateRecordingStatus.ValveNotRegistered,
            result.Status);

        Assert.Empty(await sqlDatabase.DbContext
        .ProcessedMessages
        .Where(x => x.MessageType ==ProcessedMessageTypes.DeviceState)
        .ToListAsync());
    }

    [Fact]
    public async Task Handle_WhenReportIsOlder_ReturnsStaleAndPreservesCurrentState()
    {
        var sqlDatabase = await SqliteTestDatabase.CreateAsync();
        var (_, _, valve) = await CreateRegisteredValveAsync(sqlDatabase);

        valve.ReportState(ValveState.Open, Now);
        await sqlDatabase.DbContext.SaveChangesAsync();

        var dashboardEventPublisher = CreateDashboardEventPublisher();
        var handler = new RecordDeviceStateHandler(
            sqlDatabase.DbContext,
            new TestDatabaseExceptionClassifier(),
            dashboardEventPublisher.Object,
            new FixedTimeProvider(Now));

        var command = CreateCommand(
            reportedState: ValveState.Closed,
            reportedAt: Now.AddSeconds(-10));

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.Equal(DeviceStateRecordingStatus.Stale, result.Status);

        var updatedValve = await sqlDatabase.DbContext.Valves
            .SingleAsync(x => x.Id == valve.Id);

        Assert.Equal(ValveState.Open, updatedValve.ReportedState);
        Assert.Equal(Now, updatedValve.LastReportedAt);
        Assert.Equal(Now, updatedValve.LastStateChangedAt);

        // Stale reports are also acknowledged through persistent receipts.
        Assert.Equal(
            1,
            await sqlDatabase.DbContext.ProcessedMessages
            .Where(x => x.MessageType == ProcessedMessageTypes.DeviceState)
            .CountAsync());
        dashboardEventPublisher.Verify(
            publisher => publisher.PublishValveStateRecordedAsync(
                It.IsAny<ValveStateRecordedEvent>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    private static async Task<(Device Device, Zone Zone, Valve Valve)>
        CreateRegisteredValveAsync(SqliteTestDatabase sqlDatabase)
    {
        var device = Device.Register("ESP32-001", "Water Monitor", Now);
        var zone = Zone.Register(device.Id, "zone-1", "Garden", Now);
        var valve = Valve.Register(zone.Id, Now);

        sqlDatabase.DbContext.Devices.Add(device);
        sqlDatabase.DbContext.Zones.Add(zone);
        sqlDatabase.DbContext.Valves.Add(valve);

        await sqlDatabase.DbContext.SaveChangesAsync();

        return (device, zone, valve);
    }

    private static Mock<IDashboardEventPublisher>
        CreateDashboardEventPublisher()
    {
        var publisher = new Mock<IDashboardEventPublisher>();
        publisher
            .Setup(x => x.PublishValveStateRecordedAsync(
                It.IsAny<ValveStateRecordedEvent>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        return publisher;
    }

    private static RecordDeviceStateCommand CreateCommand(
        string deviceHardwareId = "ESP32-001",
        string zoneHardwareId = "zone-1",
        ValveState reportedState = ValveState.Open,
        DateTimeOffset? reportedAt = null,
        Guid? messageId= null)
    {
        return new RecordDeviceStateCommand(
            messageId?? Guid.NewGuid(),
            deviceHardwareId,
            zoneHardwareId,
            reportedState,
            reportedAt ?? Now);
    }
}