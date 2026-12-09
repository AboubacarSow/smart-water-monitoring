using Microsoft.EntityFrameworkCore;
using SmartWater.Application.Devices.Dtos;

namespace SmartWater.Application.Devices.GetAll;

public sealed record GetAllDevicesQuery : IRequest<IReadOnlyList<DeviceListItemDto>>;

public sealed class GetAllDevicesHandler
    : IRequestHandler<GetAllDevicesQuery, IReadOnlyList<DeviceListItemDto>>
{
    private readonly IApplicationDbContext _context;

    public GetAllDevicesHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async ValueTask<IReadOnlyList<DeviceListItemDto>> Handle(
        GetAllDevicesQuery request,
        CancellationToken cancellationToken)
    {
        return await _context.Devices
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new DeviceListItemDto(
                x.Id,
                x.HardwareId,
                x.Name,
                x.FirmwareVersion,
                x.Status,
                x.LastSeenAt,
                _context.Zones.Count(zone => zone.DeviceId == x.Id)))
            .ToListAsync(cancellationToken);
    }
}