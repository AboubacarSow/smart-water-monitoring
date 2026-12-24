using SmartWater.Domain.Enums;
using SmartWater.Domain.Models;

namespace SmartWater.Application.Dashboard.Events;

public sealed record ValveStateRecordedEvent(
    string DeviceHardwareId,
    string ZoneHardwareId,
    ValveState ReportedState,
    DateTimeOffset ReportedAt,
    ZoneSafety? Safety = null);
