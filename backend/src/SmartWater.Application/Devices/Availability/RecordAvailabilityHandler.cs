using SmartWater.Application.Abstractions.Dashboard;
using SmartWater.Application.Dashboard.Events;
using SmartWater.Application.Models;
using SmartWater.Domain.Enums;

namespace SmartWater.Application.Devices.Availability;
public enum AvailabilityResultStatus
{
    Recorded,
    Duplicate,
    DeviceNotRegistered,
    Stale
}
public sealed record RecordDeviceAvailabilityResult(
    AvailabilityResultStatus Status);


public record RecordAvailabilityCommand(
    string DeviceHardwareId,
    Guid MessageId,
    DateTimeOffset ReportedAt,
    DeviceStatus Status) : IRequest<RecordDeviceAvailabilityResult>;

public enum DeviceAvailabilityStatus
{
    Online,
    Offline
}
public sealed class RecordDeviceAvailabilityValidator
    : AbstractValidator<RecordAvailabilityCommand>
{
    public RecordDeviceAvailabilityValidator()
    {
        RuleFor(x => x.MessageId)
            .NotEmpty();

        RuleFor(x => x.DeviceHardwareId)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.Status)
            .Must(status =>
                status == DeviceStatus.Online ||
                status == DeviceStatus.Offline)
            .WithMessage("Availability status must be Online or Offline.");

        RuleFor(x => x.ReportedAt)
            .NotEmpty();
    }
}


public sealed class RecordAvailabilityHandler
    : IRequestHandler<
        RecordAvailabilityCommand,
        RecordDeviceAvailabilityResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IDatabaseExceptionClassifier _exceptionClassifier;
    private readonly IDashboardEventPublisher _dashboardEventPublisher;
    private readonly TimeProvider _timeProvider;

    public RecordAvailabilityHandler(
        IApplicationDbContext context,
        IDatabaseExceptionClassifier exceptionClassifier,
        IDashboardEventPublisher dashboardEventPublisher,
        TimeProvider timeProvider)
    {
        _context = context;
        _exceptionClassifier = exceptionClassifier;
        _dashboardEventPublisher = dashboardEventPublisher;
        _timeProvider = timeProvider;
    }

    public async ValueTask<RecordDeviceAvailabilityResult> Handle(
        RecordAvailabilityCommand request,
        CancellationToken cancellationToken)
    {
        var alreadyProcessed = await _context.ProcessedMessages
            .AnyAsync(
                x => x.MessageId == request.MessageId,
                cancellationToken);

        if (alreadyProcessed)
        {
            return new RecordDeviceAvailabilityResult(
                AvailabilityResultStatus.Duplicate);
        }

        var device = await _context.Devices
            .FirstOrDefaultAsync(
                x => x.HardwareId == request.DeviceHardwareId,
                cancellationToken);

        if (device is null)
        {
            return new RecordDeviceAvailabilityResult(
                AvailabilityResultStatus.DeviceNotRegistered);
        }

        // Ignore reports older than the latest accepted availability report.
        bool isStale =false;
        
        if (device.LastAvailabilityReportedAt.HasValue &&
            request.ReportedAt < device.LastAvailabilityReportedAt.Value)
        {
            
           isStale = true;
        }
        else
        {
            if (request.Status == DeviceStatus.Online)
            {
                device.MarkSeen(request.ReportedAt);
            }
            else
            {
                device.MarkOffline(request.ReportedAt);
            }
        }
       

        var processedMessage = ProcessedMessage.Create(
            request.MessageId,
            device.Id,
            null,
            ProcessedMessageTypes.Availability,
            _timeProvider.GetUtcNow());

        _context.ProcessedMessages.Add(processedMessage);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);

            if (!isStale)
            {
                await _dashboardEventPublisher.PublishDeviceStatusRecordedAsync(
                    new DeviceStatusRecordedEvent(
                        device.HardwareId,
                        device.Status,
                        device.LastSeenAt),
                    cancellationToken);
            }

            return new RecordDeviceAvailabilityResult(
                isStale
                    ? AvailabilityResultStatus.Stale
                    : AvailabilityResultStatus.Recorded);
        }
        catch (DbUpdateException exception)
            when (_exceptionClassifier.IsUniqueConstraintViolation(
                exception,
                "PK_ProcessedMessages"))
        {
            return new RecordDeviceAvailabilityResult(
                AvailabilityResultStatus.Duplicate);
        }
    }
}
