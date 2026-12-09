namespace SmartWater.Application.Dashboard;

public sealed record TelemetryRecordedEvent(
    Guid MeasurementId,
    string DeviceHardwareId,
    string ZoneHardwareId,
    double FlowRateLitersPerMinute,
    double TotalVolumeLiters,
    DateTimeOffset MeasuredAt);