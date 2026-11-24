namespace SmartWater.Application.Messaging.Contracts;

public sealed record DeviceAvailabilityMessage(
    int SchemaVersion,
    Guid MessageId,
    string DeviceId,
    DateTimeOffset OccurredAt,
    string Status);