using SmartWater.Application.Valves.Dtos;

namespace SmartWater.Application.Valves.GetByDeviceZone;

public sealed record GetValveByDeviceZoneQuery(
    string DeviceHardwareId,
    string ZoneHardwareId) : IRequest<GetValveByDeviceZoneResult>;

public enum GetValveByDeviceZoneStatus
{
    Found,
    DeviceNotFound,
    ZoneNotFound,
    ValveNotFound
}

public sealed record GetValveByDeviceZoneResult(
    GetValveByDeviceZoneStatus Status,
    ValveDto? Valve);

public sealed class GetValveByDeviceZoneHandler
    : IRequestHandler<GetValveByDeviceZoneQuery, GetValveByDeviceZoneResult>
{
    private readonly IApplicationDbContext _context;

    public GetValveByDeviceZoneHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async ValueTask<GetValveByDeviceZoneResult> Handle(
        GetValveByDeviceZoneQuery request,
        CancellationToken cancellationToken)
    {
        var deviceId = await _context.Devices
            .AsNoTracking()
            .Where(x => x.HardwareId == request.DeviceHardwareId)
            .Select(x => (Guid?)x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (deviceId is null)
        {
            return new GetValveByDeviceZoneResult(
                GetValveByDeviceZoneStatus.DeviceNotFound,
                null);
        }

        var zone = await _context.Zones
            .AsNoTracking()
            .Where(x =>
                x.DeviceId == deviceId.Value &&
                x.HardwareZoneId == request.ZoneHardwareId)
            .Select(x => new { x.Id, x.HardwareZoneId, x.Name })
            .FirstOrDefaultAsync(cancellationToken);

        if (zone is null)
        {
            return new GetValveByDeviceZoneResult(
                GetValveByDeviceZoneStatus.ZoneNotFound,
                null);
        }

        var valve = await _context.Valves
            .AsNoTracking()
            .Where(x => x.ZoneId == zone.Id)
            .Select(x => new ValveDto(
                x.Id,
                request.DeviceHardwareId,
                zone.HardwareZoneId,
                zone.Name,
                x.ReportedState,
                x.LastReportedAt,
                x.LastStateChangedAt,
                x.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return valve is null
            ? new GetValveByDeviceZoneResult(
                GetValveByDeviceZoneStatus.ValveNotFound,
                null)
            : new GetValveByDeviceZoneResult(
                GetValveByDeviceZoneStatus.Found,
                valve);
    }
}
