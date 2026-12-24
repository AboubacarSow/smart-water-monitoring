
using Microsoft.EntityFrameworkCore;
using SmartWater.Application.Abstractions.Dashboard;
using SmartWater.Application.Dashboard.Events;
using SmartWater.Application.LeakEvents.Recording;
using SmartWater.Application.LeakEvents.Dtos;
using SmartWater.Application.Models;
using SmartWater.Domain.Entities;
using SmartWater.Domain.Enums;
using SmartWater.Tests.Infrastructure;

namespace SmartWater.Tests.Application.LeakEvents.Recording;

public sealed class RecordLeakEventHandlerTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 11, 24, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_WhenDeviceAndZoneExist_RecordsLeakEvent()
    {
        var sqlDatabase = await SqliteTestDatabase.CreateAsync();
        var (device, zone) = await CreateRegisteredZoneAsync(sqlDatabase);
        var publisher = new CapturingDashboardEventPublisher(
            () => sqlDatabase.DbContext.LeakEvents.Any());

        var handler = CreateHandler(sqlDatabase, publisher);
        var command = CreateCommand();

        var result = await handler.Handle(
            command,
            CancellationToken.None);

        Assert.Equal(LeakEventRecordingStatus.Recorded, result.Status);

        var leakEvent = await sqlDatabase.DbContext.LeakEvents
            .SingleAsync();

        Assert.Equal(device.Id, leakEvent.DeviceId);
        Assert.Equal(zone.Id, leakEvent.ZoneId);
        Assert.Equal(LeakDetectionSource.PhysicalSensor, leakEvent.DetectionSource);
        Assert.Equal(LeakSeverity.High, leakEvent.Severity);
        Assert.Equal(LeakEventStatus.Active, leakEvent.Status);
        Assert.Equal(Now, leakEvent.DetectedAt);
        Assert.Null(leakEvent.AcknowledgedAt);
        Assert.Null(leakEvent.ResolvedAt);

        var processedMessage = await sqlDatabase.DbContext.ProcessedMessages
            .SingleAsync(
                x => x.MessageType == ProcessedMessageTypes.LeakEvent);

        Assert.Equal(command.MessageId, processedMessage.MessageId);
        Assert.Equal(device.Id, processedMessage.DeviceId);
        Assert.Equal(zone.Id, processedMessage.ZoneId);

        var publishedEvent = Assert.Single(publisher.LeakEvents);
        Assert.True(publisher.EventWasPublishedAfterPersistence);
        Assert.Equal(leakEvent.Id, publishedEvent.Id);
        Assert.Equal(device.HardwareId, publishedEvent.DeviceHardwareId);
        Assert.Equal(zone.HardwareZoneId, publishedEvent.ZoneHardwareId);
        Assert.Equal(LeakEventStatus.Active, publishedEvent.Status);
        Assert.Equal(Now, publishedEvent.DetectedAt);
    }

    [Fact]
    public async Task Handle_WhenMessageWasAlreadyProcessed_ReturnsDuplicate()
    {
        var sqlDatabase = await SqliteTestDatabase.CreateAsync();
        await CreateRegisteredZoneAsync(sqlDatabase);

        var publisher = new CapturingDashboardEventPublisher();
        var handler = CreateHandler(sqlDatabase, publisher);
        var command = CreateCommand(messageId: Guid.NewGuid());

        var firstResult = await handler.Handle(
            command,
            CancellationToken.None);

        var secondResult = await handler.Handle(
            command,
            CancellationToken.None);

        Assert.Equal(LeakEventRecordingStatus.Recorded, firstResult.Status);
        Assert.Equal(LeakEventRecordingStatus.Duplicate, secondResult.Status);

        Assert.Equal(
            1,
            await sqlDatabase.DbContext.LeakEvents.CountAsync());

        Assert.Equal(
            1,
            await sqlDatabase.DbContext.ProcessedMessages
                .Where(x => x.MessageType == ProcessedMessageTypes.LeakEvent)
                .CountAsync());
        Assert.Single(publisher.LeakEvents);
    }

    [Fact]
    public async Task Handle_WhenDeviceDoesNotExist_ReturnsDeviceNotRegistered()
    {
        var sqlDatabase = await SqliteTestDatabase.CreateAsync();
        var handler = CreateHandler(sqlDatabase);

        var result = await handler.Handle(
            CreateCommand(),
            CancellationToken.None);

        Assert.Equal(
            LeakEventRecordingStatus.DeviceNotRegistered,
            result.Status);

        Assert.Empty(await sqlDatabase.DbContext.LeakEvents.ToListAsync());

        Assert.Empty(await sqlDatabase.DbContext.ProcessedMessages
            .Where(x => x.MessageType == ProcessedMessageTypes.LeakEvent)
            .ToListAsync());
    }

    [Fact]
    public async Task Handle_WhenZoneDoesNotExist_ReturnsZoneNotRegistered()
    {
        var sqlDatabase = await SqliteTestDatabase.CreateAsync();

        var device = Device.Register(
            "ESP32-001",
            "Water Monitor",
            Now);

        sqlDatabase.DbContext.Devices.Add(device);
        await sqlDatabase.DbContext.SaveChangesAsync();

        var handler = CreateHandler(sqlDatabase);

        var result = await handler.Handle(
            CreateCommand(),
            CancellationToken.None);

        Assert.Equal(
            LeakEventRecordingStatus.ZoneNotRegistered,
            result.Status);

        Assert.Empty(await sqlDatabase.DbContext.LeakEvents.ToListAsync());

        Assert.Empty(await sqlDatabase.DbContext.ProcessedMessages
            .Where(x => x.MessageType == ProcessedMessageTypes.LeakEvent)
            .ToListAsync());
    }

    [Fact]
    public async Task Handle_WhenZoneBelongsToAnotherDevice_ReturnsZoneNotRegistered()
    {
        var sqlDatabase = await SqliteTestDatabase.CreateAsync();

        var firstDevice = Device.Register(
            "ESP32-001",
            "Water Monitor",
            Now);

        var secondDevice = Device.Register(
            "ESP32-002",
            "Other Monitor",
            Now);

        var zone = Zone.Register(
            secondDevice.Id,
            "zone-1",
            "Garden",
            Now);

        sqlDatabase.DbContext.Devices.AddRange(
            firstDevice,
            secondDevice);

        sqlDatabase.DbContext.Zones.Add(zone);

        await sqlDatabase.DbContext.SaveChangesAsync();

        var handler = CreateHandler(sqlDatabase);

        var result = await handler.Handle(
            CreateCommand(),
            CancellationToken.None);

        Assert.Equal(
            LeakEventRecordingStatus.ZoneNotRegistered,
            result.Status);

        Assert.Empty(await sqlDatabase.DbContext.LeakEvents.ToListAsync());

        Assert.Empty(await sqlDatabase.DbContext.ProcessedMessages
            .Where(x => x.MessageType == ProcessedMessageTypes.LeakEvent)
            .ToListAsync());
    }

    private static RecordLeakEventHandler CreateHandler(
        SqliteTestDatabase sqlDatabase,
        CapturingDashboardEventPublisher? publisher = null)
    {
        return new RecordLeakEventHandler(
            sqlDatabase.DbContext,
            new TestDatabaseExceptionClassifier(),
            new FixedTimeProvider(Now),
            publisher ?? new CapturingDashboardEventPublisher());
    }

    private sealed class CapturingDashboardEventPublisher(
        Func<bool>? isEventPersisted = null) : IDashboardEventPublisher
    {
        public Task PublishDeviceStatusRecordedAsync(
            SmartWater.Application.Dashboard.Events.DeviceStatusRecordedEvent notification,
            CancellationToken cancellationToken) => Task.CompletedTask;

        public List<LeakEventDto> LeakEvents { get; } = [];

        public bool EventWasPublishedAfterPersistence { get; private set; }

        public Task PublishTelemetryRecordedAsync(
            TelemetryRecordedEvent notification,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task PublishLeakEventRecordedAsync(
            LeakEventDto notification,
            CancellationToken cancellationToken)
        {
            EventWasPublishedAfterPersistence =
                isEventPersisted?.Invoke() ?? false;
            LeakEvents.Add(notification);
            return Task.CompletedTask;
        }

        public Task PublishValveStateRecordedAsync(
            ValveStateRecordedEvent notification,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private static async Task<(Device Device, Zone Zone)>
        CreateRegisteredZoneAsync(SqliteTestDatabase sqlDatabase)
    {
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

        return (device, zone);
    }

    private static RecordLeakEventCommand CreateCommand(
        string deviceHardwareId = "ESP32-001",
        string zoneHardwareId = "zone-1",
        LeakDetectionSource detectionSource = LeakDetectionSource.PhysicalSensor,
        LeakSeverity severity = LeakSeverity.High,
        DateTimeOffset? detectedAt = null,
        Guid? messageId = null)
    {
        return new RecordLeakEventCommand(
            messageId ?? Guid.NewGuid(),
            deviceHardwareId,
            zoneHardwareId,
            detectionSource,
            severity,
            detectedAt ?? Now);
    }
}
