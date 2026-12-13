using SmartWater.Application.Valves.Dtos;

namespace SmartWater.Application.Valves.Get;

public sealed record GetValveQuery(Guid ValveId) : IRequest<GetValveResult>;

public enum GetValveStatus
{
    Found,
    NotFound
}

public sealed record GetValveResult(
    GetValveStatus Status,
    ValveDto? Valve);

public sealed class GetValveHandler
    : IRequestHandler<GetValveQuery, GetValveResult>
{
    private readonly IApplicationDbContext _context;

    public GetValveHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async ValueTask<GetValveResult> Handle(
        GetValveQuery request,
        CancellationToken cancellationToken)
    {
        var valve = await (
                from valveEntity in _context.Valves.AsNoTracking()
                join zone in _context.Zones.AsNoTracking()
                    on valveEntity.ZoneId equals zone.Id
                join device in _context.Devices.AsNoTracking()
                    on zone.DeviceId equals device.Id
                where valveEntity.Id == request.ValveId
                select new ValveDto(
                    valveEntity.Id,
                    device.HardwareId,
                    zone.HardwareZoneId,
                    zone.Name,
                    valveEntity.ReportedState,
                    valveEntity.LastReportedAt,
                    valveEntity.LastStateChangedAt,
                    valveEntity.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return valve is null
            ? new GetValveResult(GetValveStatus.NotFound, null)
            : new GetValveResult(GetValveStatus.Found, valve);
    }
}
