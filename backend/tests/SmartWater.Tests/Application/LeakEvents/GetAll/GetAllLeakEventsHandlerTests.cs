using SmartWater.Application.LeakEvents.GetAll;
using SmartWater.Domain.Entities;
using SmartWater.Domain.Enums;
using SmartWater.Tests.Infrastructure;

namespace SmartWater.Tests.Application.LeakEvents.GetAll;

public sealed class GetAllLeakEventsHandlerTests
{
    private static readonly DateTimeOffset Start =
        new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_AppliesFiltersAndLimit()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var firstDevice = Device.Register("device-1", "First", Start);
        var secondDevice = Device.Register("device-2", "Second", Start);
        var firstZone = Zone.Register(firstDevice.Id, "zone-1", "Garden", Start);
        var secondZone = Zone.Register(secondDevice.Id, "zone-2", "Kitchen", Start);
        var matchingEvents = Enumerable.Range(1, 3)
            .Select(minute => LeakEvent.Detect(
                firstDevice.Id,
                firstZone.Id,
                LeakDetectionSource.PhysicalSensor,
                LeakSeverity.High,
                Start.AddMinutes(minute)))
            .ToArray();
        var otherDeviceEvent = LeakEvent.Detect(
            secondDevice.Id,
            secondZone.Id,
            LeakDetectionSource.PhysicalSensor,
            LeakSeverity.High,
            Start.AddMinutes(4));
        var otherStatusEvent = LeakEvent.Detect(
            firstDevice.Id,
            firstZone.Id,
            LeakDetectionSource.RuleBased,
            LeakSeverity.Low,
            Start.AddMinutes(5));
        otherStatusEvent.Acknowledge(Start.AddMinutes(6));

        database.DbContext.Devices.AddRange(firstDevice, secondDevice);
        database.DbContext.Zones.AddRange(firstZone, secondZone);
        database.DbContext.LeakEvents.AddRange(
            matchingEvents.Concat([otherDeviceEvent, otherStatusEvent]));
        await database.DbContext.SaveChangesAsync();

        var result = await new GetAllLeakEventsHandler(database.DbContext)
            .Handle(
                new GetAllLeakEventsQuery(
                    LeakEventStatus.Active,
                    firstDevice.HardwareId,
                    firstZone.HardwareZoneId,
                    Start.AddMinutes(2),
                    Start.AddMinutes(3),
                    1),
                CancellationToken.None);

        var leakEvent = Assert.Single(result);
        Assert.Equal(Start.AddMinutes(3), leakEvent.DetectedAt);
        Assert.Equal(firstDevice.HardwareId, leakEvent.DeviceHardwareId);
        Assert.Equal(firstZone.HardwareZoneId, leakEvent.ZoneHardwareId);
    }

    [Fact]
    public async Task Handle_WithoutStatusFilter_ReturnsHistoricalEventsNewestFirst()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var device = Device.Register("device-1", "First", Start);
        var zone = Zone.Register(device.Id, "zone-1", "Garden", Start);
        var active = LeakEvent.Detect(
            device.Id,
            zone.Id,
            LeakDetectionSource.PhysicalSensor,
            LeakSeverity.High,
            Start.AddMinutes(1));
        var resolved = LeakEvent.Detect(
            device.Id,
            zone.Id,
            LeakDetectionSource.RuleBased,
            LeakSeverity.Low,
            Start.AddMinutes(2));
        resolved.Resolve(Start.AddMinutes(3));

        database.DbContext.Devices.Add(device);
        database.DbContext.Zones.Add(zone);
        database.DbContext.LeakEvents.AddRange(active, resolved);
        await database.DbContext.SaveChangesAsync();

        var result = await new GetAllLeakEventsHandler(database.DbContext)
            .Handle(
                new GetAllLeakEventsQuery(
                    null,
                    null,
                    null,
                    null,
                    null,
                    100),
                CancellationToken.None);

        Assert.Equal(
            [resolved.Id, active.Id],
            result.Select(x => x.Id).ToArray());
        Assert.Equal(LeakEventStatus.Resolved, result[0].Status);
        Assert.Equal(LeakEventStatus.Active, result[1].Status);
    }
}
