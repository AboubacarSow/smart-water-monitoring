using SmartWater.Domain.Enums;

namespace SmartWater.Application.ValveCommands.Dtos;

public sealed record ValveCommandDto(
    Guid Id,
    string DeviceHardwareId,
    string ZoneHardwareId,
    ValveState TargetState,
    ValveCommandStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? AcknowledgedAt,
    DateTimeOffset? ExecutedAt,
    DateTimeOffset? FailedAt,
    string? FailureReason,
    ValveCommandType Type);
