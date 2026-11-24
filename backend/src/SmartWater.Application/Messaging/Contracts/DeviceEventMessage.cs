namespace SmartWater.Application.Messaging.Contracts;

public sealed record DeviceEventMessage(
    int SchemaVersion,
    Guid MessageId,
    string DeviceId,
    DateTimeOffset OccurredAt,
    string ZoneId,
    string EventType,
    string Source,
    string Severity);
