using SmartWater.Application.Telemetry.SearchBy;
using SmartWater.Domain.Entities;
using SmartWater.Domain.Models;
using SmartWater.Tests.Infrastructure;

namespace SmartWater.Tests.Application.Telemetry.SearchBy;

public sealed class GetZoneTelemetryHandlerTests
{
    private static readonly DateTimeOffset Start =
        new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_WhenZoneDoesNotBelongToDevice_ReturnsNotFound()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var firstDevice = Device.Register("device-1", "First", Start);
        var secondDevice = Device.Register("device-2", "Second", Start);
        var zone = Zone.Register(secondDevice.Id, "zone-1", "Garden", Start);
        database.DbContext.Devices.AddRange(firstDevice, secondDevice);
        database.DbContext.Zones.Add(zone);
        await database.DbContext.SaveChangesAsync();

        var result = await new GetZoneTelemetryHandler(database.DbContext)
            .Handle(
                new GetZoneTelemetryQuery(
                    firstDevice.HardwareId,
                    zone.HardwareZoneId,
                    null,
                    null,
                    null),
                CancellationToken.None);

        Assert.Equal(GetTelemetryStatus.ZoneNotFound, result.Status);
        Assert.Empty(result.Measurements);
    }

    [Fact]
    public async Task Handle_AppliesDateFiltersAndLimitInDescendingOrder()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var device = Device.Register("device-1", "Main", Start);
        var zone = Zone.Register(device.Id, "zone-1", "Garden", Start);
        database.DbContext.Devices.Add(device);
        database.DbContext.Zones.Add(zone);

        for (var minute = 0; minute < 5; minute++)
        {
            database.DbContext.FlowMeasurements.Add(
                Measurement(device, zone, Start.AddMinutes(minute), minute));
        }

        await database.DbContext.SaveChangesAsync();

        var result = await new GetZoneTelemetryHandler(database.DbContext)
            .Handle(
                new GetZoneTelemetryQuery(
                    device.HardwareId,
                    zone.HardwareZoneId,
                    Start.AddMinutes(1),
                    Start.AddMinutes(4),
                    2),
                CancellationToken.None);

        Assert.Equal(2, result.Measurements.Count);
        Assert.Equal(
            new[] { Start.AddMinutes(4), Start.AddMinutes(3) },
            result.Measurements.Select(x => x.MeasuredAt));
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
