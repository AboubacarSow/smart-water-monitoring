using Microsoft.EntityFrameworkCore;
using SmartWater.Application.Devices.Dtos;
using SmartWater.Application.Telemetry.Dtos;

namespace SmartWater.Application.Devices.Get;

public enum GetDeviceStatus
{
    Found,
    NotFound
}

public sealed record GetDeviceResult(
    GetDeviceStatus Status,
    DeviceDto? Device);

public sealed record GetDeviceQuery(string DeviceHardwareId)
    : IRequest<GetDeviceResult>;

public sealed class GetDeviceQueryHandler
    : IRequestHandler<GetDeviceQuery, GetDeviceResult>
{
    private readonly IApplicationDbContext _context;

    public GetDeviceQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async ValueTask<GetDeviceResult> Handle(
        GetDeviceQuery request,
        CancellationToken cancellationToken)
    {
        var device = await _context.Devices
            .AsNoTracking()
            .Where(x => x.HardwareId == request.DeviceHardwareId)
            .Select(x => new
            {
                x.Id,
                x.HardwareId,
                x.Name,
                x.FirmwareVersion,
                x.Status,
                x.LastSeenAt,
                x.LastAvailabilityReportedAt
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (device is null)
        {
            return new GetDeviceResult(GetDeviceStatus.NotFound, null);
        }

        var zones = await _context.Zones
            .AsNoTracking()
            .Where(x => x.DeviceId == device.Id)
            .Select(x => new
            {
                x.Id,
                x.HardwareZoneId,
                x.Name,
                x.IsEnabled
            })
            .ToListAsync(cancellationToken);

        var zoneIds = zones.Select(x => x.Id).ToArray();
        var valves = zoneIds.Length == 0
            ? []
            : await _context.Valves
                .AsNoTracking()
                .Where(x => zoneIds.Contains(x.ZoneId))
                .Select(x => new
                {
                    x.ZoneId,
                    x.ReportedState,
                    x.LastReportedAt,
                    x.ZoneState,
                    x.LeakStatus,
                    x.ActuatorStatus,
                    x.RecoveryPending
                })
                .ToListAsync(cancellationToken);

        var measurements = zoneIds.Length == 0
            ? []
            : await _context.FlowMeasurements
                .AsNoTracking()
                .Where(x => zoneIds.Contains(x.ZoneId))
                .GroupBy(x => x.ZoneId)
                .Select(group => group
                    .OrderByDescending(x => x.MeasuredAt)
                    .Select(x => new
                    {
                        x.ZoneId,
                        Measurement = new TelemetryDto(
                            x.MessageId,
                            x.FlowRateLitersPerMinute,
                            x.TotalVolumeLiters,
                            x.MeasuredAt)
                    })
                    .First())
                .ToListAsync(cancellationToken);

        var valvesByZone = valves.ToDictionary(x => x.ZoneId);
        var measurementsByZone = measurements.ToDictionary(x => x.ZoneId);
        var deviceZones = zones
            .Select(zone =>
            {
                valvesByZone.TryGetValue(zone.Id, out var valve);
                measurementsByZone.TryGetValue(zone.Id, out var measurement);

                return new DeviceZoneDto(
                    zone.HardwareZoneId,
                    zone.Name,
                    zone.IsEnabled,
                    valve is null
                        ? null
                        : new ValveReportedStateDto(
                            valve.ReportedState,
                            valve.LastReportedAt,
                                    valve.ZoneState is null ||
                                    valve.LeakStatus is null ||
                                    valve.ActuatorStatus is null
                                        ? null
                                        : new SmartWater.Domain.Models.ZoneSafety(
                                            valve.ZoneState,
                                            valve.LeakStatus,
                                            valve.ActuatorStatus,
                                            valve.RecoveryPending)),
                    measurement?.Measurement);
            })
            .ToList();

        return new GetDeviceResult(
            GetDeviceStatus.Found,
            new DeviceDto(
                device.Id,
                device.HardwareId,
                device.Name,
                device.FirmwareVersion,
                device.Status,
                device.LastSeenAt,
                device.LastAvailabilityReportedAt,
                deviceZones));
    }
}
