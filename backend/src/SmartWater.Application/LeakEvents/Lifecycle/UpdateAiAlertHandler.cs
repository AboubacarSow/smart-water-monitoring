using SmartWater.Application.Abstractions.Dashboard;
using SmartWater.Application.LeakEvents.Dtos;
using SmartWater.Domain.Enums;

namespace SmartWater.Application.LeakEvents.Lifecycle;

public enum AiAlertAction
{
    Acknowledge,
    Resolve
}

public enum UpdateAiAlertStatus
{
    Updated,
    NotFound,
    NotAiAlert,
    InvalidTransition
}

public sealed record UpdateAiAlertCommand(Guid Id, AiAlertAction Action)
    : IRequest<UpdateAiAlertResult>;

public sealed record UpdateAiAlertResult(
    UpdateAiAlertStatus Status,
    LeakEventDto? LeakEvent = null);

/// <summary>
/// Lets a person acknowledge or resolve an AI alert. Physical leaks are
/// excluded: only the sensor may clear those.
/// </summary>
public sealed class UpdateAiAlertHandler(
    IApplicationDbContext dbContext,
    IDashboardEventPublisher dashboardEventPublisher,
    TimeProvider timeProvider)
    : IRequestHandler<UpdateAiAlertCommand, UpdateAiAlertResult>
{
    public async ValueTask<UpdateAiAlertResult> Handle(
        UpdateAiAlertCommand request,
        CancellationToken cancellationToken)
    {
        var leakEvent = await dbContext.LeakEvents
            .FirstOrDefaultAsync(x => x.Id == request.Id, cancellationToken);

        if (leakEvent is null)
            return new(UpdateAiAlertStatus.NotFound);

        if (leakEvent.DetectionSource != LeakDetectionSource.AnomalyDetection)
            return new(UpdateAiAlertStatus.NotAiAlert);

        if (leakEvent.Status == LeakEventStatus.Resolved ||
            (request.Action == AiAlertAction.Acknowledge &&
             leakEvent.Status != LeakEventStatus.Active))
        {
            return new(UpdateAiAlertStatus.InvalidTransition);
        }

        // DetectedAt comes from the device clock, which may run ahead.
        var now = timeProvider.GetUtcNow();
        if (now < leakEvent.DetectedAt)
            now = leakEvent.DetectedAt;

        if (request.Action == AiAlertAction.Acknowledge)
            leakEvent.Acknowledge(now);
        else
            leakEvent.Resolve(now);

        await dbContext.SaveChangesAsync(cancellationToken);

        var deviceHardwareId = await dbContext.Devices
            .Where(x => x.Id == leakEvent.DeviceId)
            .Select(x => x.HardwareId)
            .SingleAsync(cancellationToken);
        var zoneHardwareId = await dbContext.Zones
            .Where(x => x.Id == leakEvent.ZoneId)
            .Select(x => x.HardwareZoneId)
            .SingleAsync(cancellationToken);

        var dto = new LeakEventDto(
            leakEvent.Id,
            deviceHardwareId,
            zoneHardwareId,
            leakEvent.DetectionSource,
            leakEvent.Severity,
            leakEvent.Status,
            leakEvent.DetectedAt,
            leakEvent.AcknowledgedAt,
            leakEvent.ResolvedAt);

        await dashboardEventPublisher.PublishLeakEventRecordedAsync(
            dto,
            cancellationToken);

        return new(UpdateAiAlertStatus.Updated, dto);
    }
}
