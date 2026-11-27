namespace SmartWater.Application.ValveCommands.Acknowledgments;


using ConduitR;
using SmartWater.Application.Models;
using SmartWater.Domain.Enums;


public sealed record RecordValveCommandAcknowledgmentCommand(
    Guid MessageId,
    Guid CommandId,
    string DeviceHardwareId,
    ValveCommandStatus Status,
    string? Reason,
    DateTimeOffset ReportedAt
) : IRequest<RecordValveCommandAcknowledgmentResult>;


public enum RecordValveCommandAcknowledgmentStatus
{
    Recorded = 0,
    Duplicate = 1,
    CommandNotFound = 2,
    DeviceNotRegistered = 3,
    DeviceMismatch = 4,
    InvalidTransition = 5,
    Stale = 6
}

public sealed record RecordValveCommandAcknowledgmentResult(
    RecordValveCommandAcknowledgmentStatus Status
);

public sealed class RecordValveCommandAcknowledgmentValidator
    : AbstractValidator<RecordValveCommandAcknowledgmentCommand>
{
    public RecordValveCommandAcknowledgmentValidator()
    {
        RuleFor(x => x.MessageId)
            .NotEmpty();

        RuleFor(x => x.CommandId)
            .NotEmpty();

        RuleFor(x => x.DeviceHardwareId)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.Status)
            .Must(status =>
                status is ValveCommandStatus.Acknowledged
                    or ValveCommandStatus.Executed
                    or ValveCommandStatus.Failed)
            .WithMessage("The acknowledgment status must be Acknowledged, Executed, or Failed.");

        RuleFor(x => x.ReportedAt)
            .NotEmpty();

        RuleFor(x => x)
            .Must(x =>
                x.Status != ValveCommandStatus.Failed ||
                !string.IsNullOrWhiteSpace(x.Reason))
            .WithMessage("A failure reason is required when the command fails.");
    }
}

public sealed class RecordValveCommandAcknowledgmentHandler
    : IRequestHandler<
        RecordValveCommandAcknowledgmentCommand,
        RecordValveCommandAcknowledgmentResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IDatabaseExceptionClassifier _exceptionClassifier;
    private readonly TimeProvider _timeProvider;

    public RecordValveCommandAcknowledgmentHandler(
        IApplicationDbContext context,
        IDatabaseExceptionClassifier exceptionClassifier,
        TimeProvider timeProvider)
    {
        _context = context;
        _exceptionClassifier = exceptionClassifier;
        _timeProvider = timeProvider;
    }

    public async ValueTask<RecordValveCommandAcknowledgmentResult> Handle(
        RecordValveCommandAcknowledgmentCommand request,
        CancellationToken cancellationToken)
    {
        var alreadyProcessed = await _context.ProcessedMessages
            .AnyAsync(
                x => x.MessageId == request.MessageId,
                cancellationToken);

        if (alreadyProcessed)
        {
            return Result(
                RecordValveCommandAcknowledgmentStatus.Duplicate);
        }

        var device = await _context.Devices
            .FirstOrDefaultAsync(
                x => x.HardwareId == request.DeviceHardwareId,
                cancellationToken);

        if (device is null)
        {
            return Result(
                RecordValveCommandAcknowledgmentStatus.DeviceNotRegistered);
        }

        var valveCommand = await _context.ValveCommands
            .FirstOrDefaultAsync(
                x => x.Id == request.CommandId,
                cancellationToken);

        if (valveCommand is null)
        {
            return Result(
                RecordValveCommandAcknowledgmentStatus.CommandNotFound);
        }

        var valve = await _context.Valves
            .FirstOrDefaultAsync(
                x => x.Id == valveCommand.ValveId,
                cancellationToken);

        if (valve is null)
        {
            return Result(
                RecordValveCommandAcknowledgmentStatus.CommandNotFound);
        }

        var zone = await _context.Zones
            .FirstOrDefaultAsync(
                x => x.Id == valve.ZoneId,
                cancellationToken);

        if (zone is null)
        {
            return Result(
                RecordValveCommandAcknowledgmentStatus.CommandNotFound);
        }

        if (zone.DeviceId != device.Id)
        {
            return Result(
                RecordValveCommandAcknowledgmentStatus.DeviceMismatch);
        }

        var isStale = IsStale(
            valveCommand,
            request.Status,
            request.ReportedAt);

        if (!isStale)
        {
          
            try
            {
                switch (request.Status)
                {
                    case ValveCommandStatus.Acknowledged:
                        if (request.ReportedAt > valveCommand.ExpiresAt)
                        {
                            return Result(
                                RecordValveCommandAcknowledgmentStatus.InvalidTransition);
                        }

                        valveCommand.Acknowledge(request.ReportedAt);
                        break;

                    case ValveCommandStatus.Executed:
                        valveCommand.MarkExecuted(request.ReportedAt);
                        break;

                    case ValveCommandStatus.Failed:
                        valveCommand.MarkFailed(
                            request.ReportedAt,
                            request.Reason!);
                        break;

                    default:
                        return Result(
                            RecordValveCommandAcknowledgmentStatus.InvalidTransition);
                }
            }
            catch (InvalidOperationException)
            {
                return Result(
                    RecordValveCommandAcknowledgmentStatus.InvalidTransition);
            }
            catch (ArgumentException)
            {
                return Result(
                    RecordValveCommandAcknowledgmentStatus.InvalidTransition);
            }

        }


        RecordProcessedMessage(
            request,
            device.Id,
            zone.Id
            );
        try
        {
            await _context.SaveChangesAsync(cancellationToken);

            return Result(isStale ? RecordValveCommandAcknowledgmentStatus.Stale:
                RecordValveCommandAcknowledgmentStatus.Recorded);
        }
        catch (DbUpdateException exception)
            when (_exceptionClassifier.IsUniqueConstraintViolation(
                exception,
                "PK_ProcessedMessages"))
        {
            return Result(
                RecordValveCommandAcknowledgmentStatus.Duplicate);
        }
    }

    private static bool IsStale(
        ValveCommand command,
        ValveCommandStatus incomingStatus,
        DateTimeOffset reportedAt)
    {
        DateTimeOffset? lastTransitionAt = command.Status switch
        {
            ValveCommandStatus.Acknowledged => command.AcknowledgedAt,
            ValveCommandStatus.Executed => command.ExecutedAt,
            ValveCommandStatus.Failed => command.FailedAt,
            _ => null
        };

        if (!lastTransitionAt.HasValue)
            return false;

        // An acknowledgment that predates the latest accepted
        // transition cannot change the command's current state.
        if (reportedAt < lastTransitionAt.Value)
            return true;

        // A repeated acknowledgment with a different MessageId
        // is not a new valid transition.
        if (reportedAt == lastTransitionAt.Value &&
            incomingStatus == command.Status)
            return true;

        return false;
    }

    private void RecordProcessedMessage(
        RecordValveCommandAcknowledgmentCommand request,
        Guid deviceId,
        Guid zoneId)
    {
        var processedMessage = ProcessedMessage.Create(
            request.MessageId,
            deviceId,
            zoneId,
            ProcessedMessageTypes.CommandAcknowledgment,
            _timeProvider.GetUtcNow());

        _context.ProcessedMessages.Add(processedMessage);
        
    }

    private static RecordValveCommandAcknowledgmentResult Result(
        RecordValveCommandAcknowledgmentStatus status)
    {
        return new RecordValveCommandAcknowledgmentResult(status);
    }
}