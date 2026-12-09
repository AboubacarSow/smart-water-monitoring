using SmartWater.Domain.Enums;

namespace SmartWater.Application.LeakEvents.Dtos;

public sealed record LeakEventDto(
    Guid Id,
    string DeviceHardwareId,
    string ZoneHardwareId,
    LeakDetectionSource DetectionSource,
    LeakSeverity Severity,
    LeakEventStatus Status,
    DateTimeOffset DetectedAt,
    DateTimeOffset? AcknowledgedAt,
    DateTimeOffset? ResolvedAt);
