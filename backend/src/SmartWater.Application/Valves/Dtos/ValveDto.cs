using SmartWater.Domain.Enums;

namespace SmartWater.Application.Valves.Dtos;

public sealed record ValveDto(
    Guid Id,
    string DeviceHardwareId,
    string ZoneHardwareId,
    string ZoneName,
    ValveState ReportedState,
    DateTimeOffset? LastReportedAt,
    DateTimeOffset? LastStateChangedAt,
    DateTimeOffset CreatedAt);