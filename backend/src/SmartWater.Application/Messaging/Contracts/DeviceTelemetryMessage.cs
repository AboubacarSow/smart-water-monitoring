namespace SmartWater.Application.Messaging.Contracts;

public sealed record DeviceTelemetryMessage(
    int SchemaVersion,
    Guid MessageId,
    string DeviceId,
    DateTimeOffset OccurredAt,
    string ZoneId,
    TelemetryMeasurements Measurements);

public sealed record TelemetryMeasurements(
    double FlowRateLitersPerMinute,
    double TotalVolumeLiters);

public sealed record DeviceEventMessage(
    int SchemaVersion,
    Guid MessageId,
    string DeviceId,
    DateTimeOffset OccurredAt,
    string ZoneId,
    string EventType,
    string Source,
    string Severity);

public sealed record DeviceStateMessage(
    int SchemaVersion,
    Guid MessageId,
    string DeviceId,
    DateTimeOffset OccurredAt,
    string ZoneId,
    string ValveState);

public sealed record ValveCommandMessage(
    int SchemaVersion,
    Guid CommandId,
    string DeviceId,
    DateTimeOffset IssuedAt,
    DateTimeOffset ExpiresAt,
    string ZoneId,
    string TargetState);


public sealed record ValveCommandAcknowledgmentMessage(
    int SchemaVersion,
    Guid MessageId,
    Guid CommandId,
    string DeviceId,
    DateTimeOffset OccurredAt,
    string Status,
    string? Reason);

public sealed record DeviceAvailabilityMessage(
    int SchemaVersion,
    Guid MessageId,
    string DeviceId,
    DateTimeOffset OccurredAt,
    string Status);