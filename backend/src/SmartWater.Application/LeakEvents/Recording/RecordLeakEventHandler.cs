using ConduitR;
using SmartWater.Application.Abstractions.Dashboard;
using SmartWater.Application.LeakEvents.Dtos;
using SmartWater.Application.Models;
using SmartWater.Domain.Enums;

namespace SmartWater.Application.LeakEvents.Recording;

public sealed record RecordLeakEventCommand(
    Guid MessageId,
    string DeviceHardwareId,
    string ZoneHardwareId,
    LeakDetectionSource DetectionSource,
    LeakSeverity Severity,
    DateTimeOffset DetectedAt
) : IRequest<RecordLeakEventResult>;

public sealed record RecordLeakEventResult(
    LeakEventRecordingStatus Status);

public enum LeakEventRecordingStatus
{
    Recorded,
    Duplicate,
    DeviceNotRegistered,
    ZoneNotRegistered
}



public sealed class RecordLeakEventCommandValidator
    : AbstractValidator<RecordLeakEventCommand>
{
    public RecordLeakEventCommandValidator()
    {
        RuleFor(x => x.MessageId)
            .NotEmpty();

        RuleFor(x => x.DeviceHardwareId)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.ZoneHardwareId)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.DetectionSource)
            .IsInEnum();

        RuleFor(x => x.Severity)
            .IsInEnum();

        RuleFor(x => x.DetectedAt)
            .NotEmpty();
    }
}

public sealed class RecordLeakEventHandler
    : IRequestHandler<RecordLeakEventCommand, RecordLeakEventResult>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IDatabaseExceptionClassifier _exceptionClassifier;
    private readonly TimeProvider _timeProvider;
    private readonly IDashboardEventPublisher _dashboardEventPublisher;

    public RecordLeakEventHandler(
        IApplicationDbContext dbContext,
        IDatabaseExceptionClassifier exceptionClassifier,
        TimeProvider timeProvider,
        IDashboardEventPublisher dashboardEventPublisher)
    {
        _dbContext = dbContext;
        _exceptionClassifier = exceptionClassifier;
        _timeProvider = timeProvider;
        _dashboardEventPublisher = dashboardEventPublisher;
    }

    public async ValueTask<RecordLeakEventResult> Handle(
        RecordLeakEventCommand request,
        CancellationToken cancellationToken)
    {
        var alreadyProcessed = await _dbContext
            .ProcessedMessages
            .AnyAsync(
                x => x.MessageId == request.MessageId,
                cancellationToken);

        if (alreadyProcessed)
        {
            return new RecordLeakEventResult(
                LeakEventRecordingStatus.Duplicate);
        }

        var device = await _dbContext.Devices
            .FirstOrDefaultAsync(
                x => x.HardwareId == request.DeviceHardwareId,
                cancellationToken);

        if (device is null)
        {
            return new RecordLeakEventResult(
                LeakEventRecordingStatus.DeviceNotRegistered);
        }

        var zone = await _dbContext.Zones
            .FirstOrDefaultAsync(
                x => x.DeviceId == device.Id &&
                     x.HardwareZoneId == request.ZoneHardwareId,
                cancellationToken);

        if (zone is null)
        {
            return new RecordLeakEventResult(
                LeakEventRecordingStatus.ZoneNotRegistered);
        }

        // The device repeats an AI alert while the anomaly lasts, so keep one
        // open alert per zone instead of adding a row for every repeat.
        var leakEvent = request.DetectionSource ==
                LeakDetectionSource.AnomalyDetection
            ? await _dbContext.LeakEvents
                .Where(x => x.ZoneId == zone.Id &&
                            x.DetectionSource == request.DetectionSource &&
                            x.Status != LeakEventStatus.Resolved)
                .OrderByDescending(x => x.DetectedAt)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        if (leakEvent is not null)
        {
            leakEvent.RaiseSeverity(request.Severity);
        }
        else
        {
            leakEvent = LeakEvent.Detect(
                device.Id,
                zone.Id,
                request.DetectionSource,
                request.Severity,
                request.DetectedAt);
            _dbContext.LeakEvents.Add(leakEvent);
        }

      
        var processedMessage = ProcessedMessage.Create(
            request.MessageId,
            device.Id,
            zone.Id,
            ProcessedMessageTypes.LeakEvent,
            _timeProvider.GetUtcNow());

        _dbContext.ProcessedMessages.Add(processedMessage);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (_exceptionClassifier.IsUniqueConstraintViolation(
                exception,
                "PK_ProcessedMessages"))
        {
            return new RecordLeakEventResult(
                LeakEventRecordingStatus.Duplicate);
        }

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

        return new RecordLeakEventResult(
            LeakEventRecordingStatus.Recorded);
    }
}