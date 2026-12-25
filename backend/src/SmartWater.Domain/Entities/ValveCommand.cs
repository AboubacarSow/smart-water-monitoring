using SmartWater.Domain.Enums;

namespace SmartWater.Domain.Entities;

public sealed class ValveCommand
{
    public Guid Id { get; private set; }

    public Guid ValveId { get; private set; }

    public ValveState TargetState { get; private set; }

    public ValveCommandType Type { get; private set; }

    public ValveCommandStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? AcknowledgedAt { get; private set; } 

    public DateTimeOffset? ExecutedAt { get; private set; }
    public DateTimeOffset? FailedAt { get; private set; }

    public string? FailureReason { get; private set; }

    private ValveCommand() { }

    private ValveCommand(
        Guid valveId,
        ValveState targetState,
        DateTimeOffset createdAt,
        DateTimeOffset expiresAt,
        ValveCommandType type)
    {
        Id = Guid.NewGuid();
        ValveId = valveId;
        TargetState = targetState;
        Type = type;
        Status = ValveCommandStatus.Pending;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
    }

    public static ValveCommand Create(
        Guid valveId,
        ValveState targetState,
        DateTimeOffset createdAt,
        DateTimeOffset expiresAt,
        ValveCommandType type = ValveCommandType.SetState)
    {
        if (valveId == Guid.Empty)
            throw new ArgumentException(
                "Valve ID cannot be empty.",
                nameof(valveId));

        if (targetState == ValveState.Unknown)
            throw new ArgumentException(
                "Target state must be Open or Closed.",
                nameof(targetState));

        if (expiresAt <= createdAt)
            throw new ArgumentException(
                "Expiration must be after creation.");

        return new ValveCommand(
            valveId,
            targetState,
            createdAt,
            expiresAt,
            type);
    }

    public void Acknowledge(DateTimeOffset acknowledgedAt)
    {
        EnsurePending();

        if (acknowledgedAt > ExpiresAt)
            throw new InvalidOperationException(
                "An expired command cannot be acknowledged.");

        if (acknowledgedAt < CreatedAt)
            throw new ArgumentException(
                "Acknowledgment cannot precede command creation.");

        Status = ValveCommandStatus.Acknowledged;
        AcknowledgedAt = acknowledgedAt;
    }

    public void MarkExecuted(DateTimeOffset executedAt)
    {
        if (Status != ValveCommandStatus.Acknowledged)
            throw new InvalidOperationException(
                "Only acknowledged commands can be executed.");

    
        if (executedAt < AcknowledgedAt!.Value)
            throw new ArgumentException(
                "Execution cannot precede acknowledgment.");

        Status = ValveCommandStatus.Executed;
        ExecutedAt = executedAt;
    }

    public void MarkFailed(
        DateTimeOffset failedAt,
        string reason)
    {
        if (Status is ValveCommandStatus.Executed
            or ValveCommandStatus.Failed
            or ValveCommandStatus.Expired)
            throw new InvalidOperationException(
                "Command is already in a terminal state.");

        if (failedAt < CreatedAt)
            throw new ArgumentException(
                "Failure time cannot precede command creation.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException(
                "Failure reason cannot be empty.",
                nameof(reason));

        Status = ValveCommandStatus.Failed;
        FailedAt = failedAt;
        FailureReason = reason.Trim();
    }

    public void MarkExpired(DateTimeOffset currentTime)
    {
        if (Status is ValveCommandStatus.Executed
            or ValveCommandStatus.Failed
            or ValveCommandStatus.Expired)
            return;

        if (currentTime < ExpiresAt)
            throw new InvalidOperationException(
                "Command has not expired yet.");

        Status = ValveCommandStatus.Expired;
    }

    private void EnsurePending()
    {
        if (Status != ValveCommandStatus.Pending)
            throw new InvalidOperationException(
                "Command is not pending.");
    }
}