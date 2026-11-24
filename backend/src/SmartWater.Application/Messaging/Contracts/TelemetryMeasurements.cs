namespace SmartWater.Application.Messaging.Contracts;

public sealed record TelemetryMeasurements(
    double FlowRateLitersPerMinute,
    double TotalVolumeLiters);
