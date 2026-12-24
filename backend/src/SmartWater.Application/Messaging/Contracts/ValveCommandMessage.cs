namespace SmartWater.Application.Messaging.Contracts;

public sealed record ValveCommandMessage(
    int SchemaVersion,
    Guid CommandId,
    string DeviceId,
    DateTimeOffset IssuedAt,
    DateTimeOffset ExpiresAt,
    string ZoneId,
    string TargetState,
    string? CommandType = null);
