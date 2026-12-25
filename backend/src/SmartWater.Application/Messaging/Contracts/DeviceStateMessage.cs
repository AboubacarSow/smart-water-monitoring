namespace SmartWater.Application.Messaging.Contracts;

public sealed record DeviceStateMessage(
    int SchemaVersion,
    Guid MessageId,
    string DeviceId,
    DateTimeOffset OccurredAt,
    string ZoneId,
    string ValveState,
    string? ZoneState = null,
    string? LeakStatus = null,
    string? ActuatorStatus = null,
    bool RecoveryPending = false);
