using SmartWater.Domain.Enums;

namespace SmartWater.Domain.Entities;

public sealed class LeakEvent
{
    public Guid Id { get; private set; }

    public Guid DeviceId { get; private set; }

    public Guid ZoneId { get; private set; }

    public LeakDetectionSource DetectionSource { get; private set; }

    public LeakSeverity Severity { get; private set; }

    public LeakEventStatus Status { get; private set; }

    public DateTimeOffset DetectedAt { get; private set; }

    public DateTimeOffset? AcknowledgedAt { get; private set; }

    public DateTimeOffset? ResolvedAt { get; private set; }

    private LeakEvent() { }

    private LeakEvent(
        Guid deviceId,
        Guid zoneId,
        LeakDetectionSource detectionSource,
        LeakSeverity severity,
        DateTimeOffset detectedAt)
    {
        Id = Guid.NewGuid();
        DeviceId = deviceId;
        ZoneId = zoneId;
        DetectionSource = detectionSource;
        Severity = severity;
        Status = LeakEventStatus.Active;
        DetectedAt = detectedAt;
    }

    public static LeakEvent Detect(
        Guid deviceId,
        Guid zoneId,
        LeakDetectionSource detectionSource,
        LeakSeverity severity,
        DateTimeOffset detectedAt)
    {
        if (deviceId == Guid.Empty)
            throw new ArgumentException(
                "Device ID cannot be empty.",
                nameof(deviceId));

        if (zoneId == Guid.Empty)
            throw new ArgumentException(
                "Zone ID cannot be empty.",
                nameof(zoneId));

        return new LeakEvent(
            deviceId,
            zoneId,
            detectionSource,
            severity,
            detectedAt);
    }

    /// <summary>Raises the severity; a lower report never downgrades it.</summary>
    public void RaiseSeverity(LeakSeverity severity)
    {
        if (Status == LeakEventStatus.Resolved)
            throw new InvalidOperationException(
                "A resolved leak event cannot change severity.");

        if (severity > Severity)
            Severity = severity;
    }

    public void Acknowledge(DateTimeOffset acknowledgedAt)
    {
        if (Status != LeakEventStatus.Active)
            throw new InvalidOperationException(
                "Only active leak events can be acknowledged.");

        if (acknowledgedAt < DetectedAt)
            throw new ArgumentException(
                "Acknowledgment cannot precede detection.");

        Status = LeakEventStatus.Acknowledged;
        AcknowledgedAt = acknowledgedAt;
    }

    public void Resolve(DateTimeOffset resolvedAt)
    {
        if (Status == LeakEventStatus.Resolved)
            throw new InvalidOperationException(
                "Leak event is already resolved.");

        if (resolvedAt < DetectedAt)
            throw new ArgumentException(
                "Resolution cannot precede detection.");

        Status = LeakEventStatus.Resolved;
        ResolvedAt = resolvedAt;
    }
}