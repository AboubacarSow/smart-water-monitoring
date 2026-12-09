using Microsoft.EntityFrameworkCore;
using SmartWater.Application.Abstractions.Queries;
using SmartWater.Application.Telemetry.Dtos;

namespace SmartWater.Application.Telemetry.SearchBy;

public enum GetTelemetryStatus
{
    Found,
    DeviceNotFound,
    ZoneNotFound
}

public sealed record GetZoneTelemetryQuery(
    string DeviceHardwareId,
    string ZoneHardwareId,
    DateTimeOffset? From,
    DateTimeOffset? To,
    int? Limit) : IRequest<GetZoneTelemetryResult>;

public sealed record GetZoneTelemetryResult(
    GetTelemetryStatus Status,
    IReadOnlyList<TelemetryDto> Measurements);

public sealed class GetZoneTelemetryHandler
    : IRequestHandler<GetZoneTelemetryQuery, GetZoneTelemetryResult>
{
    private readonly IApplicationDbContext _context;

    public GetZoneTelemetryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async ValueTask<GetZoneTelemetryResult> Handle(
        GetZoneTelemetryQuery request,
        CancellationToken cancellationToken)
    {
        var deviceId = await _context.Devices
            .AsNoTracking()
            .Where(x => x.HardwareId == request.DeviceHardwareId)
            .Select(x => (Guid?)x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (deviceId is null)
        {
            return new GetZoneTelemetryResult(
                GetTelemetryStatus.DeviceNotFound,
                []);
        }

        var zoneId = await _context.Zones
            .AsNoTracking()
            .Where(x =>
                x.DeviceId == deviceId.Value &&
                x.HardwareZoneId == request.ZoneHardwareId)
            .Select(x => (Guid?)x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (zoneId is null)
        {
            return new GetZoneTelemetryResult(
                GetTelemetryStatus.ZoneNotFound,
                []);
        }

        var query = _context.FlowMeasurements
            .AsNoTracking()
            .Where(x => x.ZoneId == zoneId.Value);

        if (request.From.HasValue)
        {
            query = query.Where(x => x.MeasuredAt >= request.From.Value);
        }

        if (request.To.HasValue)
        {
            query = query.Where(x => x.MeasuredAt <= request.To.Value);
        }

        var measurements = await query
            .OrderByDescending(x => x.MeasuredAt)
            .Take(ReadQueryLimit.Normalize(request.Limit))
            .Select(x => new TelemetryDto(
                x.MessageId,
                x.FlowRateLitersPerMinute,
                x.TotalVolumeLiters,
                x.MeasuredAt))
            .ToListAsync(cancellationToken);

        return new GetZoneTelemetryResult(
            GetTelemetryStatus.Found,
            measurements);
    }
}
