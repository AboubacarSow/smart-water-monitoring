namespace SmartWater.Application.Messaging.Contracts;

public sealed record DeviceTelemetryMessage(
    int SchemaVersion,
    Guid MessageId,
    string DeviceId,
    DateTimeOffset OccurredAt,
    string ZoneId,
    TelemetryMeasurements Measurements);
