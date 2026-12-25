using Microsoft.EntityFrameworkCore;
using SmartWater.Application.Dashboard.Dtos;
using SmartWater.Application.Devices.Dtos;
using SmartWater.Application.LeakEvents.Dtos;
using SmartWater.Application.Telemetry.Dtos;
using SmartWater.Domain.Enums;


namespace SmartWater.Application.Dashboard.Get;

public sealed record GetDashboardQuery : IRequest<DashboardDto>;

public sealed class GetDashboardQueryHandler
    : IRequestHandler<GetDashboardQuery, DashboardDto>
{
    private readonly IApplicationDbContext _context;

    public GetDashboardQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async ValueTask<DashboardDto> Handle(
        GetDashboardQuery request,
        CancellationToken cancellationToken)
    {
        var devices = await _context.Devices
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new
            {
                x.Id,
                x.HardwareId,
                x.Name,
                x.FirmwareVersion,
                x.Status,
                x.LastSeenAt
            })
            .ToListAsync(cancellationToken);

        var deviceIds = devices.Select(x => x.Id).ToArray();
        var zones = deviceIds.Length == 0
            ? []
            : await _context.Zones
                .AsNoTracking()
                .Where(x => deviceIds.Contains(x.DeviceId))
                .Select(x => new
                {
                    x.Id,
                    x.DeviceId,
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
                .OrderBy(x => x.MeasuredAt)
                .Select(x => new
                {
                    x.ZoneId,
                    Measurement = new TelemetryDto(
                        x.MessageId,
                        x.FlowRateLitersPerMinute,
                        x.TotalVolumeLiters,
                        x.MeasuredAt)
                })
                .ToListAsync(cancellationToken);

        var valvesByZone = valves.ToDictionary(x => x.ZoneId);
        var measurementsByZone = measurements
            .GroupBy(x => x.ZoneId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<TelemetryDto>)group
                    .Select(x => x.Measurement)
                    .ToList());
        var zonesByDevice = zones
            .GroupBy(x => x.DeviceId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<DeviceZoneWithAllTelemetryDto>)group
                    .Select(zone =>
                    {
                        valvesByZone.TryGetValue(zone.Id, out var valve);
                        var zoneMeasurements = measurementsByZone
                            .GetValueOrDefault(zone.Id, Array.Empty<TelemetryDto>());

                        return new DeviceZoneWithAllTelemetryDto(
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
                            zoneMeasurements.LastOrDefault(),
                            zoneMeasurements);
                    })
                    .ToList());

        var dashboardDevices = devices
            .Select(device => new DashboardDeviceDto(
                device.HardwareId,
                device.Name,
                device.FirmwareVersion,
                device.Status,
                device.LastSeenAt,
                zonesByDevice.GetValueOrDefault(
                    device.Id,
                    Array.Empty<DeviceZoneWithAllTelemetryDto>())))
            .ToList();

        var activeLeakStatuses = new[]
        {
            LeakEventStatus.Active,
            LeakEventStatus.Acknowledged
        };
        var leakEvents = await (
            from leakEvent in _context.LeakEvents.AsNoTracking()
            join device in _context.Devices.AsNoTracking()
                on leakEvent.DeviceId equals device.Id
            join zone in _context.Zones.AsNoTracking()
                on leakEvent.ZoneId equals zone.Id
            where activeLeakStatuses.Contains(leakEvent.Status)
            orderby leakEvent.DetectedAt descending
            select new LeakEventDto(
                leakEvent.Id,
                device.HardwareId,
                zone.HardwareZoneId,
                leakEvent.DetectionSource,
                leakEvent.Severity,
                leakEvent.Status,
                leakEvent.DetectedAt,
                leakEvent.AcknowledgedAt,
                leakEvent.ResolvedAt))
            .ToListAsync(cancellationToken);

        return new DashboardDto(dashboardDevices, leakEvents);
    }
}