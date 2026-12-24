using SmartWater.Application.Abstractions.Queries;
using SmartWater.Application.ValveCommands.Dtos;

namespace SmartWater.Application.ValveCommands.GetAllByDeviceZone;

public sealed record GetAllByDeviceZoneQuery(
    string DeviceHardwareId,
    string ZoneHardwareId,
    int? Limit = null) : IRequest<IReadOnlyList<ValveCommandDto>>;

public sealed class GetAllByDeviceZoneHandler
    : IRequestHandler<GetAllByDeviceZoneQuery, IReadOnlyList<ValveCommandDto>>
{
    private readonly IApplicationDbContext _context;

    public GetAllByDeviceZoneHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async ValueTask<IReadOnlyList<ValveCommandDto>> Handle(
        GetAllByDeviceZoneQuery request,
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
                where device.HardwareId == request.DeviceHardwareId &&
                      zone.HardwareZoneId == request.ZoneHardwareId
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


