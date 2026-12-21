using Moq;
using SmartWater.Application.Abstractions.Dashboard;
using SmartWater.Application.LeakEvents.Dtos;
using SmartWater.Application.LeakEvents.Recording;
using SmartWater.Domain.Entities;
using SmartWater.Domain.Enums;
using SmartWater.Tests.Infrastructure;

namespace SmartWater.Tests.Application.LeakEvents.Recording;

public sealed class ResolvePhysicalLeakEventsHandlerTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_ResolvesPhysicalLeakEventsButLeavesOtherSourcesActive()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var device = Device.Register("ESP32-001", "Water Monitor", Now);
        var zone = Zone.Register(device.Id, "zone-1", "Garden", Now);
        var physicalActive = LeakEvent.Detect(
            device.Id,
            zone.Id,
            LeakDetectionSource.PhysicalSensor,
            LeakSeverity.High,
            Now);
        var physicalAcknowledged = LeakEvent.Detect(
            device.Id,
            zone.Id,
            LeakDetectionSource.PhysicalSensor,
            LeakSeverity.Medium,
            Now.AddMinutes(1));
        physicalAcknowledged.Acknowledge(Now.AddMinutes(2));
        var ruleBased = LeakEvent.Detect(
            device.Id,
            zone.Id,
            LeakDetectionSource.RuleBased,
            LeakSeverity.High,
            Now);

        database.DbContext.Devices.Add(device);
        database.DbContext.Zones.Add(zone);
        database.DbContext.LeakEvents.AddRange(
            physicalActive,
            physicalAcknowledged,
            ruleBased);
        await database.DbContext.SaveChangesAsync();

        var publisher = new Mock<IDashboardEventPublisher>();
        publisher
            .Setup(x => x.PublishLeakEventRecordedAsync(
                It.IsAny<LeakEventDto>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var handler = new ResolvePhysicalLeakEventsHandler(
            database.DbContext,
            new TestDatabaseExceptionClassifier(),
            publisher.Object,
            new FixedTimeProvider(Now.AddMinutes(3)));

        var result = await handler.Handle(
            new ResolvePhysicalLeakEventsCommand(
                Guid.NewGuid(),
                device.HardwareId,
                zone.HardwareZoneId,
                Now.AddMinutes(3)),
            CancellationToken.None);

        Assert.Equal(PhysicalLeakResolutionStatus.Resolved, result.Status);
        Assert.Equal(LeakEventStatus.Resolved, physicalActive.Status);
        Assert.Equal(Now.AddMinutes(3), physicalActive.ResolvedAt);
        Assert.Equal(LeakEventStatus.Resolved, physicalAcknowledged.Status);
        Assert.Equal(LeakEventStatus.Active, ruleBased.Status);
        publisher.Verify(
            x => x.PublishLeakEventRecordedAsync(
                It.IsAny<LeakEventDto>(),
                It.IsAny<CancellationToken>()),
            Times.Exactly(2));
    }

    [Fact]
    public async Task Handle_WhenAlreadyClear_RecordsReceiptWithoutPublishing()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var device = Device.Register("ESP32-001", "Water Monitor", Now);
        var zone = Zone.Register(device.Id, "zone-1", "Garden", Now);
        database.DbContext.Devices.Add(device);
        database.DbContext.Zones.Add(zone);
        await database.DbContext.SaveChangesAsync();

        var publisher = new Mock<IDashboardEventPublisher>();
        var handler = new ResolvePhysicalLeakEventsHandler(
            database.DbContext,
            new TestDatabaseExceptionClassifier(),
            publisher.Object,
            new FixedTimeProvider(Now));

        var result = await handler.Handle(
            new ResolvePhysicalLeakEventsCommand(
                Guid.NewGuid(),
                device.HardwareId,
                zone.HardwareZoneId,
                Now),
            CancellationToken.None);

        Assert.Equal(PhysicalLeakResolutionStatus.AlreadyClear, result.Status);
        Assert.Single(database.DbContext.ProcessedMessages);
        publisher.Verify(
            x => x.PublishLeakEventRecordedAsync(
                It.IsAny<LeakEventDto>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
