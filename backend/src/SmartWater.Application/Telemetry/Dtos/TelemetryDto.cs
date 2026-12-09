namespace SmartWater.Application.Telemetry.Dtos;

public sealed record TelemetryDto(
    Guid MessageId,
    double FlowRateLitersPerMinute,
    double TotalVolumeLiters,
    DateTimeOffset MeasuredAt);
