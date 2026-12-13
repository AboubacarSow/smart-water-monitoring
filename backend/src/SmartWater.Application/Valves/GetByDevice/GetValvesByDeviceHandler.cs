using SmartWater.Application.Abstractions.Queries;
using SmartWater.Application.Valves.Dtos;

namespace SmartWater.Application.Valves.GetByDevice;

public sealed record GetValvesByDeviceQuery(
    string DeviceHardwareId,
    int? Limit = null) : IRequest<GetValvesByDeviceResult>;

public enum GetValvesByDeviceStatus
{
    Found,
    DeviceNotFound
}

public sealed record GetValvesByDeviceResult(
    GetValvesByDeviceStatus Status,
    IReadOnlyList<ValveDto> Valves);

public sealed class GetValvesByDeviceHandler
    : IRequestHandler<GetValvesByDeviceQuery, GetValvesByDeviceResult>
{
    private readonly IApplicationDbContext _context;

    public GetValvesByDeviceHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async ValueTask<GetValvesByDeviceResult> Handle(
        GetValvesByDeviceQuery request,
        CancellationToken cancellationToken)
    {
        var deviceId = await _context.Devices
            .AsNoTracking()
            .Where(x => x.HardwareId == request.DeviceHardwareId)
            .Select(x => (Guid?)x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (deviceId is null)
        {
            return new GetValvesByDeviceResult(
                GetValvesByDeviceStatus.DeviceNotFound,
                []);
        }

        var valves = await (
                from valve in _context.Valves.AsNoTracking()
                join zone in _context.Zones.AsNoTracking()
                    on valve.ZoneId equals zone.Id
                join device in _context.Devices.AsNoTracking()
                    on zone.DeviceId equals device.Id
                where device.Id == deviceId.Value
                orderby zone.HardwareZoneId
                select new ValveDto(
                    valve.Id,
                    device.HardwareId,
                    zone.HardwareZoneId,
                    zone.Name,
                    valve.ReportedState,
                    valve.LastReportedAt,
                    valve.LastStateChangedAt,
                    valve.CreatedAt))
            .Take(ReadQueryLimit.Normalize(request.Limit))
            .ToListAsync(cancellationToken);

        return new GetValvesByDeviceResult(
            GetValvesByDeviceStatus.Found,
            valves);
    }
}
