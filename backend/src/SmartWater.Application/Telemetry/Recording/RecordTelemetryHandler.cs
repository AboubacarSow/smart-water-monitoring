
namespace SmartWater.Application.Telemetry.Recording;

using SmartWater.Application.Abstractions.Dashboard;
using SmartWater.Application.Dashboard.Events;


public sealed record RecordTelemetryCommand(
    Guid MessageId,
    string DeviceHardwareId,
    string ZoneHardwareId,
    double FlowRateLitersPerMinute,
    double TotalVolumeLiters,
    DateTimeOffset MeasuredAt)
    : IRequest<RecordTelemetryResult>;

public enum TelemetryRecordingStatus
{
    Recorded,
    Duplicate,
    DeviceNotRegistered,
    ZoneNotRegistered
}

public sealed record RecordTelemetryResult(
    TelemetryRecordingStatus Status,
    Guid? MeasurementId = null);

public sealed class RecordTelemetryCommandValidator
    : AbstractValidator<RecordTelemetryCommand>
{
    public RecordTelemetryCommandValidator()
    {
        RuleFor(x => x.MessageId)
            .NotEmpty();

        RuleFor(x => x.DeviceHardwareId)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.ZoneHardwareId)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.FlowRateLitersPerMinute)
            .GreaterThanOrEqualTo(0)
            .Must(double.IsFinite)
            .WithMessage("Flow rate must be finite.");

        RuleFor(x => x.TotalVolumeLiters)
            .GreaterThanOrEqualTo(0)
            .Must(double.IsFinite)
            .WithMessage("Total volume must be finite.");

        RuleFor(x => x.MeasuredAt)
            .NotEmpty();
    }
}

public sealed class RecordTelemetryCommandHandler
    : IRequestHandler<RecordTelemetryCommand, RecordTelemetryResult>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IDashboardEventPublisher _dashboardEventPublisher;

    public RecordTelemetryCommandHandler(
        IApplicationDbContext dbContext,
        IDashboardEventPublisher dashboardEventPublisher)
    {
        _dbContext = dbContext;
        _dashboardEventPublisher = dashboardEventPublisher;
    }

    public async ValueTask<RecordTelemetryResult> Handle(
        RecordTelemetryCommand request,
        CancellationToken cancellationToken)
    {
        // QoS 1 can deliver the same message more than once.
        var alreadyProcessed = await _dbContext.FlowMeasurements
            .AnyAsync(
                x => x.MessageId == request.MessageId,
                cancellationToken);

        if (alreadyProcessed)
        {
            return new RecordTelemetryResult(
                TelemetryRecordingStatus.Duplicate);
        }

        var device = await _dbContext.Devices
            .SingleOrDefaultAsync(
                x => x.HardwareId == request.DeviceHardwareId,
                cancellationToken);

        if (device is null)
        {
            return new RecordTelemetryResult(
                TelemetryRecordingStatus.DeviceNotRegistered);
        }

        var zone = await _dbContext.Zones
            .SingleOrDefaultAsync(
                x => x.DeviceId == device.Id &&
                     x.HardwareZoneId == request.ZoneHardwareId,
                cancellationToken);

        if (zone is null)
        {
            return new RecordTelemetryResult(
                TelemetryRecordingStatus.ZoneNotRegistered);
        }

        var measurement = FlowMeasurement.Create(
            request.MessageId,
            device.Id,
            zone.Id,
            request.FlowRateLitersPerMinute,
            request.TotalVolumeLiters,
            request.MeasuredAt);

        _dbContext.FlowMeasurements.Add(measurement);

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _dashboardEventPublisher.PublishTelemetryRecordedAsync(
        new TelemetryRecordedEvent(
            measurement.MessageId,
            request.DeviceHardwareId,
            request.ZoneHardwareId,
            request.FlowRateLitersPerMinute,
            request.TotalVolumeLiters,
            request.MeasuredAt),
        cancellationToken);

        return new RecordTelemetryResult(
            TelemetryRecordingStatus.Recorded,
            measurement.MessageId);
    }
}