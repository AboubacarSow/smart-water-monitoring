using SmartWater.Domain.Enums;
using SmartWater.Domain.Models;

namespace SmartWater.Domain.Entities;

public sealed class Valve
{
    public Guid Id { get; private set; }

    public Guid ZoneId { get; private set; }

    public ValveState ReportedState { get; private set; }

    public DateTimeOffset? LastReportedAt { get; private set; }

    public DateTimeOffset? LastStateChangedAt { get; private set; }

    // Null when the firmware does not report safety details.
    public string? ZoneState { get; private set; }

    public string? LeakStatus { get; private set; }

    public string? ActuatorStatus { get; private set; }

    public bool RecoveryPending { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    private Valve() { }

    private Valve(
        Guid zoneId,
        DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid();
        ZoneId = zoneId;
        ReportedState = ValveState.Unknown;
        CreatedAt = createdAt;
    }

    public static Valve Register(
        Guid zoneId,
        DateTimeOffset createdAt)
    {
        if (zoneId == Guid.Empty)
            throw new ArgumentException(
                "Zone ID cannot be empty.",
                nameof(zoneId));

        return new Valve(zoneId, createdAt);
    }

    public void ReportState(
        ValveState state,
        DateTimeOffset reportedAt,
        ZoneSafety? safety = null)
    {
        if (state == ValveState.Unknown)
            throw new ArgumentException(
                "A reported state must be Open or Closed.",
                nameof(state));

        if (LastReportedAt.HasValue &&
            reportedAt < LastReportedAt.Value)
            return;

        if (ReportedState != state)
            LastStateChangedAt = reportedAt;

        ReportedState = state;
        LastReportedAt = reportedAt;
        ZoneState = safety?.ZoneState;
        LeakStatus = safety?.LeakStatus;
        ActuatorStatus = safety?.ActuatorStatus;
        RecoveryPending = safety?.RecoveryPending ?? false;
    }
}

