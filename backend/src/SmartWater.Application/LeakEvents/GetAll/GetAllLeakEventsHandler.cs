using Microsoft.EntityFrameworkCore;
using SmartWater.Application.Abstractions.Queries;
using SmartWater.Application.LeakEvents.Dtos;
using SmartWater.Domain.Enums;

namespace SmartWater.Application.LeakEvents.GetAll;

public sealed record GetAllLeakEventsQuery(
    LeakEventStatus? Status,
    string? DeviceHardwareId,
    string? ZoneHardwareId,
    DateTimeOffset? From,
    DateTimeOffset? To,
    int? Limit) : IRequest<IReadOnlyList<LeakEventDto>>;

public sealed class GetAllLeakEventsHandler
    : IRequestHandler<GetAllLeakEventsQuery, IReadOnlyList<LeakEventDto>>
{
    private readonly IApplicationDbContext _context;

    public GetAllLeakEventsHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async ValueTask<IReadOnlyList<LeakEventDto>> Handle(
        GetAllLeakEventsQuery request,
        CancellationToken cancellationToken)
    {
        var query =
            from leakEvent in _context.LeakEvents.AsNoTracking()
            join device in _context.Devices.AsNoTracking()
                on leakEvent.DeviceId equals device.Id
            join zone in _context.Zones.AsNoTracking()
                on leakEvent.ZoneId equals zone.Id
            select new { leakEvent, device, zone };

        if (request.Status.HasValue)
        {
            query = query.Where(x => x.leakEvent.Status == request.Status.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.DeviceHardwareId))
        {
            query = query.Where(x =>
                x.device.HardwareId == request.DeviceHardwareId);
        }

        if (!string.IsNullOrWhiteSpace(request.ZoneHardwareId))
        {
            query = query.Where(x =>
                x.zone.HardwareZoneId == request.ZoneHardwareId);
        }

        if (request.From.HasValue)
        {
            query = query.Where(x =>
                x.leakEvent.DetectedAt >= request.From.Value);
        }

        if (request.To.HasValue)
        {
            query = query.Where(x =>
                x.leakEvent.DetectedAt <= request.To.Value);
        }

        return await query
            .OrderByDescending(x => x.leakEvent.DetectedAt)
            .Take(ReadQueryLimit.Normalize(request.Limit))
            .Select(x => new LeakEventDto(
                x.leakEvent.Id,
                x.device.HardwareId,
                x.zone.HardwareZoneId,
                x.leakEvent.DetectionSource,
                x.leakEvent.Severity,
                x.leakEvent.Status,
                x.leakEvent.DetectedAt,
                x.leakEvent.AcknowledgedAt,
                x.leakEvent.ResolvedAt))
            .ToListAsync(cancellationToken);
    }
}
