using SmartWater.Domain.Enums;

namespace SmartWater.Application.Dashboard.Events;

public sealed record DeviceStatusRecordedEvent(
    string DeviceHardwareId,
    DeviceStatus Status,
    DateTimeOffset? LastSeenAt);
