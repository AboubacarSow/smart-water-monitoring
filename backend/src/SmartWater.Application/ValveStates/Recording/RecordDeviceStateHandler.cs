using SmartWater.Application.Models;
using SmartWater.Application.Abstractions.Dashboard;
using SmartWater.Application.Dashboard.Events;
using SmartWater.Domain.Enums;
using SmartWater.Domain.Models;

namespace SmartWater.Application.ValveStates.Recording;

public sealed record RecordDeviceStateCommand(
    Guid MessageId,
    string DeviceHardwareId,
    string ZoneHardwareId,
    ValveState ReportedState,
    DateTimeOffset ReportedAt,
    ZoneSafety? Safety = null)
    : IRequest<RecordDeviceStateResult>;

public sealed record RecordDeviceStateResult(
    DeviceStateRecordingStatus Status);
public enum DeviceStateRecordingStatus
{
    Recorded,
    Duplicate,
    DeviceNotRegistered,
    ZoneNotRegistered,
    ValveNotRegistered,
    Stale
}

public sealed class RecordDeviceStateCommandValidator
    : AbstractValidator<RecordDeviceStateCommand>
{
    public RecordDeviceStateCommandValidator()
    {
        RuleFor(x => x.MessageId)
            .NotEmpty();

        RuleFor(x => x.DeviceHardwareId)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.ZoneHardwareId)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.ReportedState)
            .Must(state =>
                state == ValveState.Open ||
                state == ValveState.Closed)
            .WithMessage("Reported state must be Open or Closed.");

        RuleFor(x => x.ReportedAt)
            .NotEmpty();
    }
}


public sealed class RecordDeviceStateHandler
    : IRequestHandler<RecordDeviceStateCommand, RecordDeviceStateResult>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IDatabaseExceptionClassifier _exceptionClassifier;
    private readonly IDashboardEventPublisher _dashboardEventPublisher;
    private readonly TimeProvider _timeProvider ;

    public RecordDeviceStateHandler(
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

    public async ValueTask<RecordDeviceStateResult> Handle(
        RecordDeviceStateCommand request,
        CancellationToken cancellationToken)
    {
        // 1. Check whether this message has already been processed.
        var alreadyProcessed = await _dbContext.ProcessedMessages
            .AnyAsync(
                x => x.MessageId == request.MessageId,
                cancellationToken);

        if (alreadyProcessed)
            return Result(DeviceStateRecordingStatus.Duplicate);

        // 2. Resolve the device.
        var device = await _dbContext.Devices
            .SingleOrDefaultAsync(
                x => x.HardwareId == request.DeviceHardwareId,
                cancellationToken);

        if (device is null)
            return Result(DeviceStateRecordingStatus.DeviceNotRegistered);

        // 3. Resolve the zone belonging to that device.
        var zone = await _dbContext.Zones
            .SingleOrDefaultAsync(
                x => x.DeviceId == device.Id &&
                     x.HardwareZoneId == request.ZoneHardwareId,
                cancellationToken);

        if (zone is null)
            return Result(DeviceStateRecordingStatus.ZoneNotRegistered);

        // 4. Resolve the valve belonging to that zone.
        var valve = await _dbContext.Valves
            .SingleOrDefaultAsync(
                x => x.ZoneId == zone.Id,
                cancellationToken);

        if (valve is null)
            return Result(DeviceStateRecordingStatus.ValveNotRegistered);

        // 5. Determine whether the report is stale.
        var isStale = valve.LastReportedAt.HasValue &&
                      request.ReportedAt < valve.LastReportedAt.Value;

        if (!isStale)
        {
            valve.ReportState(
                request.ReportedState,
                request.ReportedAt,
                request.Safety);
        }

        // 6. Persist a receipt even for stale reports.
        var processedMessage = ProcessedMessage.Create(
            request.MessageId,
            device.Id,
            zone.Id,
            ProcessedMessageTypes.DeviceState,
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
            return new RecordDeviceStateResult(
                DeviceStateRecordingStatus.Duplicate);
        }

        if (!isStale)
        {
            await _dashboardEventPublisher.PublishValveStateRecordedAsync(
                new ValveStateRecordedEvent(
                    request.DeviceHardwareId,
                    request.ZoneHardwareId,
                    request.ReportedState,
                    request.ReportedAt,
                    request.Safety),
                cancellationToken);
        }

        return Result(
            isStale
                ? DeviceStateRecordingStatus.Stale
                : DeviceStateRecordingStatus.Recorded);
    }

    private static RecordDeviceStateResult Result(
        DeviceStateRecordingStatus status)
        => new(status);
}
