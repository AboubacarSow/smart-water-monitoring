using SmartWater.Domain.Entities;
using SmartWater.Domain.Enums;

namespace SmartWater.Tests.Domain;

public class LeakEventTests
{
    [Fact]
    public void Detect_ShouldCreateActiveLeakEvent()
    {
        var deviceId = Guid.NewGuid();
        var zoneId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        var leakEvent = LeakEvent.Detect(
            deviceId,
            zoneId,
            LeakDetectionSource.PhysicalSensor,
            LeakSeverity.High,
            now);

        Assert.NotEqual(Guid.Empty, leakEvent.Id);
        Assert.Equal(deviceId, leakEvent.DeviceId);
        Assert.Equal(zoneId, leakEvent.ZoneId);
        Assert.Equal(
            LeakDetectionSource.PhysicalSensor,
            leakEvent.DetectionSource);
        Assert.Equal(LeakSeverity.High, leakEvent.Severity);
        Assert.Equal(LeakEventStatus.Active, leakEvent.Status);
        Assert.Equal(now, leakEvent.DetectedAt);
        Assert.Null(leakEvent.AcknowledgedAt);
        Assert.Null(leakEvent.ResolvedAt);
    }

    [Fact]
    public void Detect_ShouldRejectEmptyDeviceId()
    {
        Assert.Throws<ArgumentException>(() =>
            LeakEvent.Detect(
                Guid.Empty,
                Guid.NewGuid(),
                LeakDetectionSource.RuleBased,
                LeakSeverity.Medium,
                DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Detect_ShouldRejectEmptyZoneId()
    {
        Assert.Throws<ArgumentException>(() =>
            LeakEvent.Detect(
                Guid.NewGuid(),
                Guid.Empty,
                LeakDetectionSource.RuleBased,
                LeakSeverity.Medium,
                DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Acknowledge_ShouldUpdateStatusAndTimestamp()
    {
        var detectedAt = DateTimeOffset.UtcNow;
        var acknowledgedAt = detectedAt.AddMinutes(1);
        var leakEvent = CreateLeakEvent(detectedAt);

        leakEvent.Acknowledge(acknowledgedAt);

        Assert.Equal(LeakEventStatus.Acknowledged, leakEvent.Status);
        Assert.Equal(acknowledgedAt, leakEvent.AcknowledgedAt);
    }

    [Fact]
    public void Acknowledge_ShouldRejectAlreadyAcknowledgedEvent()
    {
        var detectedAt = DateTimeOffset.UtcNow;
        var leakEvent = CreateLeakEvent(detectedAt);

        leakEvent.Acknowledge(detectedAt.AddMinutes(1));

        Assert.Throws<InvalidOperationException>(() =>
            leakEvent.Acknowledge(detectedAt.AddMinutes(2)));
    }

    [Fact]
    public void Acknowledge_ShouldRejectResolvedEvent()
    {
        var detectedAt = DateTimeOffset.UtcNow;
        var leakEvent = CreateLeakEvent(detectedAt);

        leakEvent.Resolve(detectedAt.AddMinutes(1));

        Assert.Throws<InvalidOperationException>(() =>
            leakEvent.Acknowledge(detectedAt.AddMinutes(2)));
    }

    [Fact]
    public void Acknowledge_ShouldRejectTimestampBeforeDetection()
    {
        var detectedAt = DateTimeOffset.UtcNow;
        var leakEvent = CreateLeakEvent(detectedAt);

        Assert.Throws<ArgumentException>(() =>
            leakEvent.Acknowledge(detectedAt.AddSeconds(-1)));
    }

    [Fact]
    public void Resolve_ShouldResolveActiveEvent()
    {
        var detectedAt = DateTimeOffset.UtcNow;
        var resolvedAt = detectedAt.AddMinutes(5);
        var leakEvent = CreateLeakEvent(detectedAt);

        leakEvent.Resolve(resolvedAt);

        Assert.Equal(LeakEventStatus.Resolved, leakEvent.Status);
        Assert.Equal(resolvedAt, leakEvent.ResolvedAt);
    }

    [Fact]
    public void Resolve_ShouldResolveAcknowledgedEvent()
    {
        var detectedAt = DateTimeOffset.UtcNow;
        var leakEvent = CreateLeakEvent(detectedAt);

        leakEvent.Acknowledge(detectedAt.AddMinutes(1));
        leakEvent.Resolve(detectedAt.AddMinutes(2));

        Assert.Equal(LeakEventStatus.Resolved, leakEvent.Status);
        Assert.Equal(
            detectedAt.AddMinutes(2),
            leakEvent.ResolvedAt);
    }

    [Fact]
    public void Resolve_ShouldRejectAlreadyResolvedEvent()
    {
        var detectedAt = DateTimeOffset.UtcNow;
        var leakEvent = CreateLeakEvent(detectedAt);

        leakEvent.Resolve(detectedAt.AddMinutes(1));

        Assert.Throws<InvalidOperationException>(() =>
            leakEvent.Resolve(detectedAt.AddMinutes(2)));
    }

    [Fact]
    public void Resolve_ShouldRejectTimestampBeforeDetection()
    {
        var detectedAt = DateTimeOffset.UtcNow;
        var leakEvent = CreateLeakEvent(detectedAt);

        Assert.Throws<ArgumentException>(() =>
            leakEvent.Resolve(detectedAt.AddSeconds(-1)));
    }

    private static LeakEvent CreateLeakEvent(DateTimeOffset detectedAt)
    {
        return LeakEvent.Detect(
            Guid.NewGuid(),
            Guid.NewGuid(),
            LeakDetectionSource.PhysicalSensor,
            LeakSeverity.High,
            detectedAt);
    }
}