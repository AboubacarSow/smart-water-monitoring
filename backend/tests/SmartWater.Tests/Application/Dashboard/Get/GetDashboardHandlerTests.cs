using SmartWater.Application.Dashboard.Get;
using SmartWater.Domain.Entities;
using SmartWater.Domain.Enums;
using SmartWater.Domain.Models;
using SmartWater.Tests.Infrastructure;

namespace SmartWater.Tests.Application.Dashboard.Get;

public sealed class GetDashboardHandlerTests
{
    private static readonly DateTimeOffset Start =
        new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_WhenDatabaseIsEmpty_ReturnsEmptyCollections()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var handler = new GetDashboardQueryHandler(database.DbContext);

        var result = await handler.Handle(
            new GetDashboardQuery(),
            CancellationToken.None);

        Assert.Empty(result.Devices);
        Assert.Empty(result.LeakEvents);
    }

    [Fact]
    public async Task Handle_ReturnsZonesWithLatestAndAllTelemetry()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var device = Device.Register("device-1", "Main", Start);
        var garden = Zone.Register(device.Id, "zone-1", "Garden", Start);
        var kitchen = Zone.Register(device.Id, "zone-2", "Kitchen", Start);
        var valve = Valve.Register(garden.Id, Start);
        valve.ReportState(ValveState.Open, Start.AddMinutes(1));
        var valveCommand = ValveCommand.Create(
            valve.Id,
            ValveState.Closed,
            Start.AddMinutes(2),
            Start.AddHours(1));

        database.DbContext.Devices.Add(device);
        database.DbContext.Zones.AddRange(garden, kitchen);
        database.DbContext.Valves.Add(valve);
        database.DbContext.ValveCommands.Add(valveCommand);
        database.DbContext.FlowMeasurements.AddRange(
            Measurement(device, garden, Start.AddMinutes(2), 2),
            Measurement(device, garden, Start.AddMinutes(1), 1));
        await database.DbContext.SaveChangesAsync();

        var result = await new GetDashboardQueryHandler(database.DbContext)
            .Handle(new GetDashboardQuery(), CancellationToken.None);

        var dashboardDevice = Assert.Single(result.Devices);
        Assert.Equal(2, dashboardDevice.Zones.Count);

        var gardenResult = Assert.Single(
            dashboardDevice.Zones,
            zone => zone.HardwareId == "zone-1");
        Assert.Equal(ValveState.Open, gardenResult.Valve?.ReportedState);
        Assert.Equal(Start.AddMinutes(1), gardenResult.Valve?.LastReportedAt);
        Assert.Equal(
            Start.AddMinutes(2),
            gardenResult.LatestMeasurement?.MeasuredAt);
        Assert.Equal(2, gardenResult.LatestMeasurement?.FlowRateLitersPerMinute);
        Assert.Equal(
            new[] { Start.AddMinutes(1), Start.AddMinutes(2) },
            gardenResult.Measurements.Select(x => x.MeasuredAt));

        var kitchenResult = Assert.Single(
            dashboardDevice.Zones,
            zone => zone.HardwareId == "zone-2");
        Assert.Null(kitchenResult.Valve);
        Assert.Null(kitchenResult.LatestMeasurement);
        Assert.Empty(kitchenResult.Measurements);
    }

    [Fact]
    public async Task Handle_IncludesActiveAndAcknowledgedButNotResolvedLeaks()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var device = Device.Register("device-1", "Main", Start);
        var zone = Zone.Register(device.Id, "zone-1", "Garden", Start);
        var active = LeakEvent.Detect(
            device.Id,
            zone.Id,
            LeakDetectionSource.PhysicalSensor,
            LeakSeverity.High,
            Start);
        var acknowledged = LeakEvent.Detect(
            device.Id,
            zone.Id,
            LeakDetectionSource.RuleBased,
            LeakSeverity.Medium,
            Start.AddMinutes(1));
        acknowledged.Acknowledge(Start.AddMinutes(2));
        var resolved = LeakEvent.Detect(
            device.Id,
            zone.Id,
            LeakDetectionSource.AnomalyDetection,
            LeakSeverity.Low,
            Start.AddMinutes(3));
        resolved.Resolve(Start.AddMinutes(4));

        database.DbContext.Devices.Add(device);
        database.DbContext.Zones.Add(zone);
        database.DbContext.LeakEvents.AddRange(active, acknowledged, resolved);
        await database.DbContext.SaveChangesAsync();

        var result = await new GetDashboardQueryHandler(database.DbContext)
            .Handle(new GetDashboardQuery(), CancellationToken.None);

        Assert.Equal(2, result.LeakEvents.Count);
        Assert.Contains(result.LeakEvents, x => x.Status == LeakEventStatus.Active);
        Assert.Contains(
            result.LeakEvents,
            x => x.Status == LeakEventStatus.Acknowledged &&
                 x.AcknowledgedAt == Start.AddMinutes(2));
        Assert.DoesNotContain(
            result.LeakEvents,
            x => x.Status == LeakEventStatus.Resolved);
    }

    private static FlowMeasurement Measurement(
        Device device,
        Zone zone,
        DateTimeOffset measuredAt,
        double flowRate)
    {
        return FlowMeasurement.Create(
            Guid.NewGuid(),
            device.Id,
            zone.Id,
            flowRate,
            flowRate * 10,
            measuredAt);
    }
}
