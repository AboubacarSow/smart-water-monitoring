
using SmartWater.Domain.Models;

namespace SmartWater.Tests.Domain;

public class FlowMeasurementTests
{
    [Fact]
    public void Create_ShouldCreateValidMeasurement()
    {
        var messageId = Guid.NewGuid();
        var deviceId = Guid.NewGuid();
        var zoneId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        var measurement = FlowMeasurement.Create(
            messageId,
            deviceId,
            zoneId,
            12.5,
            145.8,
            now);

        Assert.Equal(messageId, measurement.MessageId);
        Assert.Equal(deviceId, measurement.DeviceId);
        Assert.Equal(zoneId, measurement.ZoneId);
        Assert.Equal(12.5, measurement.FlowRateLitersPerMinute);
        Assert.Equal(145.8, measurement.TotalVolumeLiters);
        Assert.Equal(now, measurement.MeasuredAt);
    }

    [Fact]
    public void Create_ShouldAllowZeroFlowRate()
    {
        var measurement = FlowMeasurement.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            0,
            0,
            DateTimeOffset.UtcNow);

        Assert.Equal(0, measurement.FlowRateLitersPerMinute);
    }

    [Fact]
    public void Create_ShouldRejectEmptyMessageId()
    {
        Assert.Throws<ArgumentException>(() =>
            FlowMeasurement.Create(
                Guid.Empty,
                Guid.NewGuid(),
                Guid.NewGuid(),
                12.5,
                0,
                DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Create_ShouldRejectEmptyDeviceId()
    {
        Assert.Throws<ArgumentException>(() =>
            FlowMeasurement.Create(
                Guid.NewGuid(),
                Guid.Empty,
                Guid.NewGuid(),
                12.5,
                0,
                DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Create_ShouldRejectEmptyZoneId()
    {
        Assert.Throws<ArgumentException>(() =>
            FlowMeasurement.Create(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.Empty,
                12.5,
                0,
                DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Create_ShouldRejectNegativeFlowRate()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            FlowMeasurement.Create(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                -1,
                0,
                DateTimeOffset.UtcNow));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void Create_ShouldRejectNonFiniteFlowRate(double flowRate)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            FlowMeasurement.Create(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                flowRate,
                0,
                DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Create_ShouldRejectNegativeTotalVolume()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            FlowMeasurement.Create(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                12.5,
                -1,
                DateTimeOffset.UtcNow));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void Create_ShouldRejectNonFiniteTotalVolume(double totalVolume)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            FlowMeasurement.Create(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                12.5,
                totalVolume,
                DateTimeOffset.UtcNow));
    }
}
