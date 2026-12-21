using SmartWater.Domain.Enums;

namespace SmartWater.Application.Dashboard.Events;

public sealed record ValveStateRecordedEvent(
    string DeviceHardwareId,
    string ZoneHardwareId,
    ValveState ReportedState,
    DateTimeOffset ReportedAt);
