namespace SmartWater.Application.Messaging.Contracts;

public sealed record ValveCommandAcknowledgmentMessage(
    int SchemaVersion,
    Guid MessageId,
    Guid CommandId,
    string DeviceId,
    DateTimeOffset OccurredAt,
    string Status,
    string? Reason);
