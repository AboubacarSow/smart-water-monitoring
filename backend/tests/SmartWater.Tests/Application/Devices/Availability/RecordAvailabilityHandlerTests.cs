using SmartWater.Application.Devices.Availability;
using SmartWater.Application.Models;
using SmartWater.Domain.Entities;
using SmartWater.Domain.Enums;
using SmartWater.Tests.Infrastructure;

namespace SmartWater.Tests.Application.Devices.Availability;

public class RecordAvailabilityHandlerTests
{
     private static readonly DateTimeOffset Now =
        new(2026, 11, 24, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_ShouldReturnRecorded_AndUpdateDevice_WhenOnlineReportIsReceived()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var device = CreateRegisteredDevice(database.DbContext, "device123");
        var handler = CreateHandler(database.DbContext);

        var request = CreateCommand(
            status: DeviceStatus.Online,
            reportedAt: Now);

        var result = await handler.Handle(request, CancellationToken.None);

        Assert.Equal(AvailabilityResultStatus.Recorded, result.Status);
        Assert.Equal(DeviceStatus.Online, device.Status);
        Assert.Equal(Now, device.LastSeenAt);
        Assert.Equal(Now, device.LastAvailabilityReportedAt);

        var processedMessage = Assert.Single(
            database.DbContext.ProcessedMessages);

        Assert.Equal(request.MessageId, processedMessage.MessageId);
        Assert.Equal(device.Id, processedMessage.DeviceId);
        Assert.Null(processedMessage.ZoneId);
        Assert.Equal(
            ProcessedMessageTypes.Availability,
            processedMessage.MessageType);
        Assert.Equal(Now, processedMessage.ProcessedAt);
    }

    [Fact]
    public async Task Handle_ShouldReturnRecorded_AndPreserveLastSeenAt_WhenOfflineReportIsReceived()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var device = CreateRegisteredDevice(database.DbContext, "device123");

        var previousSeenAt = Now.AddMinutes(-10);
        device.MarkSeen(previousSeenAt);

        await database.DbContext.SaveChangesAsync();

        var handler = CreateHandler(database.DbContext);

        var request = CreateCommand(
            status: DeviceStatus.Offline,
            reportedAt: Now);

        var result = await handler.Handle(request, CancellationToken.None);

        Assert.Equal(AvailabilityResultStatus.Recorded, result.Status);
        Assert.Equal(DeviceStatus.Offline, device.Status);
        Assert.Equal(previousSeenAt, device.LastSeenAt);
        Assert.Equal(Now, device.LastAvailabilityReportedAt);

        Assert.Single(database.DbContext.ProcessedMessages);
    }

    [Fact]
    public async Task Handle_ShouldReturnDuplicate_WhenMessageIdIsAlreadyProcessed()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var device = CreateRegisteredDevice(database.DbContext, "device123");
        var handler = CreateHandler(database.DbContext);

        var request = CreateCommand(
            status: DeviceStatus.Online,
            reportedAt: Now);

        var firstResult = await handler.Handle(
            request,
            CancellationToken.None);

        var secondResult = await handler.Handle(
            request,
            CancellationToken.None);

        Assert.Equal(AvailabilityResultStatus.Recorded, firstResult.Status);
        Assert.Equal(AvailabilityResultStatus.Duplicate, secondResult.Status);

        Assert.Equal(DeviceStatus.Online, device.Status);
        Assert.Single(database.DbContext.ProcessedMessages);
    }

    [Fact]
    public async Task Handle_ShouldReturnDeviceNotRegistered_WhenDeviceDoesNotExist()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var handler = CreateHandler(database.DbContext);

        var request = CreateCommand(
            hardwareId: "nonexistent-device",
            status: DeviceStatus.Online,
            reportedAt: Now);

        var result = await handler.Handle(
            request,
            CancellationToken.None);

        Assert.Equal(
            AvailabilityResultStatus.DeviceNotRegistered,
            result.Status);

        Assert.Empty(database.DbContext.ProcessedMessages);
    }

    [Fact]
    public async Task Handle_ShouldReturnStale_WhenReportedAtIsOlderThanLastAvailabilityReport()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var device = CreateRegisteredDevice(database.DbContext, "device123");
        var handler = CreateHandler(database.DbContext);

        var firstRequest = CreateCommand(
            status: DeviceStatus.Online,
            reportedAt: Now);

        var staleRequest = CreateCommand(
            status: DeviceStatus.Offline,
            reportedAt: Now.AddMinutes(-10));

        var firstResult = await handler.Handle(
            firstRequest,
            CancellationToken.None);

        var staleResult = await handler.Handle(
            staleRequest,
            CancellationToken.None);

        Assert.Equal(AvailabilityResultStatus.Recorded, firstResult.Status);
        Assert.Equal(AvailabilityResultStatus.Stale, staleResult.Status);

        Assert.Equal(DeviceStatus.Online, device.Status);
        Assert.Equal(Now, device.LastSeenAt);
        Assert.Equal(Now, device.LastAvailabilityReportedAt);

        Assert.Equal(2, database.DbContext.ProcessedMessages.Count());
    }

    [Fact]
    public async Task Handle_ShouldAcceptEqualTimestamp_WhenReportedAtEqualsLastAvailabilityReport()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var device = CreateRegisteredDevice(database.DbContext, "device123");
        var handler = CreateHandler(database.DbContext);

        var firstRequest = CreateCommand(
            status: DeviceStatus.Online,
            reportedAt: Now);

        var secondRequest = CreateCommand(
            status: DeviceStatus.Offline,
            reportedAt: Now);

        await handler.Handle(firstRequest, CancellationToken.None);
                
        Assert.Equal(DeviceStatus.Online, device.Status);
        var result = await handler.Handle(
            secondRequest,
            CancellationToken.None);

        Assert.Equal(AvailabilityResultStatus.Recorded, result.Status);
        Assert.Equal(DeviceStatus.Offline, device.Status);
        Assert.Equal(Now, device.LastAvailabilityReportedAt);
        Assert.Equal(2, database.DbContext.ProcessedMessages.Count());
    }

    private static RecordAvailabilityHandler CreateHandler(
        TestApplicationDbContext context)
    {
        return new RecordAvailabilityHandler(
            context,
            new TestDatabaseExceptionClassifier(),
            Moq.Mock.Of<SmartWater.Application.Abstractions.Dashboard.IDashboardEventPublisher>(),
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

    private static RecordAvailabilityCommand CreateCommand(
        string hardwareId = "device123",
        DeviceStatus status = DeviceStatus.Online,
        DateTimeOffset? reportedAt = null)
    {
        return new RecordAvailabilityCommand(
            DeviceHardwareId: hardwareId,
            MessageId: Guid.NewGuid(),
            ReportedAt: reportedAt ?? Now,
            Status: status);
    }
}