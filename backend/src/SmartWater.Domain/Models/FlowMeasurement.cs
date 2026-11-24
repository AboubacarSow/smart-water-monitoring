namespace SmartWater.Domain.Models;

public sealed class FlowMeasurement
{
    private FlowMeasurement() { }

    public Guid MessageId { get; private set; }
    public Guid DeviceId { get; private set; }
    public Guid ZoneId { get; private set; }
    public double FlowRateLitersPerMinute { get; private set; }
    public double TotalVolumeLiters { get; private set; }
    public DateTimeOffset MeasuredAt { get; private set; }

    public static FlowMeasurement Create(
        Guid messageId,
        Guid deviceId,
        Guid zoneId,
        double flowRateLitersPerMinute,
        double totalVolumeLiters,
        DateTimeOffset measuredAt)
    {
        if (messageId == Guid.Empty)
            throw new ArgumentException("Message ID is required.");
        if (deviceId == Guid.Empty)
            throw new ArgumentException("Device ID is required.");
        
        if (zoneId == Guid.Empty)
            throw new ArgumentException("Zone ID is required.");

        if (!double.IsFinite(flowRateLitersPerMinute) ||
            flowRateLitersPerMinute < 0)
            throw new ArgumentOutOfRangeException(
                nameof(flowRateLitersPerMinute));

        if (!double.IsFinite(totalVolumeLiters) ||
            totalVolumeLiters < 0)
            throw new ArgumentOutOfRangeException(
                nameof(totalVolumeLiters));

        return new FlowMeasurement
        {
            MessageId = messageId,
            DeviceId = deviceId,
            ZoneId = zoneId,
            FlowRateLitersPerMinute = flowRateLitersPerMinute,
            TotalVolumeLiters = totalVolumeLiters,
            MeasuredAt = measuredAt
        };
    }
}
