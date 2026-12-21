using SmartWater.Application.Abstractions.Dashboard;
using SmartWater.Application.LeakEvents.Dtos;
using SmartWater.Application.Models;
using SmartWater.Domain.Enums;

namespace SmartWater.Application.LeakEvents.Recording;

public sealed record ResolvePhysicalLeakEventsCommand(
    Guid MessageId,
    string DeviceHardwareId,
    string ZoneHardwareId,
    DateTimeOffset ResolvedAt)
    : IRequest<ResolvePhysicalLeakEventsResult>;

public enum PhysicalLeakResolutionStatus
{
    Resolved,
    AlreadyClear,
    Duplicate,
    DeviceNotRegistered,
    ZoneNotRegistered
}

public sealed record ResolvePhysicalLeakEventsResult(
    PhysicalLeakResolutionStatus Status);

public sealed class ResolvePhysicalLeakEventsCommandValidator
    : AbstractValidator<ResolvePhysicalLeakEventsCommand>
{
    public ResolvePhysicalLeakEventsCommandValidator()
    {
        RuleFor(x => x.MessageId)
            .NotEmpty();

        RuleFor(x => x.DeviceHardwareId)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.ZoneHardwareId)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.ResolvedAt)
            .NotEmpty();
    }
}

public sealed class ResolvePhysicalLeakEventsHandler
    : IRequestHandler<
        ResolvePhysicalLeakEventsCommand,
        ResolvePhysicalLeakEventsResult>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IDatabaseExceptionClassifier _exceptionClassifier;
    private readonly IDashboardEventPublisher _dashboardEventPublisher;
    private readonly TimeProvider _timeProvider;

    public ResolvePhysicalLeakEventsHandler(
        IApplicationDbContext dbContext,
        IDatabaseExceptionClassifier exceptionClassifier,
        IDashboardEventPublisher dashboardEventPublisher,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _exceptionClassifier = exceptionClassifier;
        _dashboardEventPublisher = dashboardEventPublisher;
        _timeProvider = timeProvider;
    }

    public async ValueTask<ResolvePhysicalLeakEventsResult> Handle(
        ResolvePhysicalLeakEventsCommand request,
        CancellationToken cancellationToken)
    {
        var alreadyProcessed = await _dbContext.ProcessedMessages
            .AnyAsync(
                x => x.MessageId == request.MessageId,
                cancellationToken);

        if (alreadyProcessed)
        {
            return Result(PhysicalLeakResolutionStatus.Duplicate);
        }

        var device = await _dbContext.Devices
            .SingleOrDefaultAsync(
                x => x.HardwareId == request.DeviceHardwareId,
                cancellationToken);

        if (device is null)
        {
            return Result(PhysicalLeakResolutionStatus.DeviceNotRegistered);
        }

        var zone = await _dbContext.Zones
            .SingleOrDefaultAsync(
                x => x.DeviceId == device.Id &&
                     x.HardwareZoneId == request.ZoneHardwareId,
                cancellationToken);

        if (zone is null)
        {
            return Result(PhysicalLeakResolutionStatus.ZoneNotRegistered);
        }

        var activeLeakEvents = await _dbContext.LeakEvents
            .Where(x =>
                x.DeviceId == device.Id &&
                x.ZoneId == zone.Id &&
                x.DetectionSource == LeakDetectionSource.PhysicalSensor &&
                (x.Status == LeakEventStatus.Active ||
                 x.Status == LeakEventStatus.Acknowledged) &&
                x.DetectedAt <= request.ResolvedAt)
            .ToListAsync(cancellationToken);

        foreach (var leakEvent in activeLeakEvents)
        {
            leakEvent.Resolve(request.ResolvedAt);
        }

        _dbContext.ProcessedMessages.Add(
            ProcessedMessage.Create(
                request.MessageId,
                device.Id,
                zone.Id,
                ProcessedMessageTypes.LeakEvent,
                _timeProvider.GetUtcNow()));

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (_exceptionClassifier.IsUniqueConstraintViolation(
                exception,
                "PK_ProcessedMessages"))
        {
            return Result(PhysicalLeakResolutionStatus.Duplicate);
        }

        foreach (var leakEvent in activeLeakEvents)
        {
            await _dashboardEventPublisher.PublishLeakEventRecordedAsync(
                new LeakEventDto(
                    leakEvent.Id,
                    device.HardwareId,
                    zone.HardwareZoneId,
                    leakEvent.DetectionSource,
                    leakEvent.Severity,
                    leakEvent.Status,
                    leakEvent.DetectedAt,
                    leakEvent.AcknowledgedAt,
                    leakEvent.ResolvedAt),
                cancellationToken);
        }

        return Result(
            activeLeakEvents.Count > 0
                ? PhysicalLeakResolutionStatus.Resolved
                : PhysicalLeakResolutionStatus.AlreadyClear);
    }

    private static ResolvePhysicalLeakEventsResult Result(
        PhysicalLeakResolutionStatus status)
        => new(status);
}
