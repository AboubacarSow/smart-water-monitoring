using SmartWater.Application.Abstractions.Queries;
using SmartWater.Application.ValveCommands.Dtos;

namespace SmartWater.Application.ValveCommands.GetAllByDevice;

public sealed record GetAllByDeviceQuery(
    string DeviceHardwareId,
    int? Limit = null) : IRequest<IReadOnlyList<ValveCommandDto>>;

public sealed class GetAllByDeviceHandler
    : IRequestHandler<GetAllByDeviceQuery, IReadOnlyList<ValveCommandDto>>
{
    private readonly IApplicationDbContext _context;

    public GetAllByDeviceHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async ValueTask<IReadOnlyList<ValveCommandDto>> Handle(
        GetAllByDeviceQuery request,
        CancellationToken cancellationToken)
    {
        return await (
                from command in _context.ValveCommands.AsNoTracking()
                join valve in _context.Valves.AsNoTracking()
                    on command.ValveId equals valve.Id
                join zone in _context.Zones.AsNoTracking()
                    on valve.ZoneId equals zone.Id
                join device in _context.Devices.AsNoTracking()
                    on zone.DeviceId equals device.Id
                where device.HardwareId == request.DeviceHardwareId
                orderby command.CreatedAt descending
                select new ValveCommandDto(
                    command.Id,
                    device.HardwareId,
                    zone.HardwareZoneId,
                    command.TargetState,
                    command.Status,
                    command.CreatedAt,
                    command.ExpiresAt,
                    command.AcknowledgedAt,
                    command.ExecutedAt,
                    command.FailedAt,
                    command.FailureReason,
                    command.Type))
            .Take(ReadQueryLimit.Normalize(request.Limit))
            .ToListAsync(cancellationToken);
    }
}
