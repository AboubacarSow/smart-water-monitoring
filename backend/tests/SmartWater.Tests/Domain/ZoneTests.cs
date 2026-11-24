using SmartWater.Domain.Entities;

namespace SmartWater.Tests.Domain;

public class ZoneTests
{
    [Fact]
    public void Register_ShouldCreateEnabledZone()
    {
        var deviceId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        var zone = Zone.Register(
            deviceId,
            "ZONE-01",
            "Garden",
            now);

        Assert.NotEqual(Guid.Empty, zone.Id);
        Assert.Equal(deviceId, zone.DeviceId);
        Assert.Equal("ZONE-01", zone.HardwareZoneId);
        Assert.Equal("Garden", zone.Name);
        Assert.True(zone.IsEnabled);
        Assert.Equal(now, zone.CreatedAt);
    }

    [Fact]
    public void Register_ShouldRejectEmptyDeviceId()
    {
        Assert.Throws<ArgumentException>(() =>
            Zone.Register(
                Guid.Empty,
                "ZONE-01",
                "Garden",
                DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Register_ShouldRejectEmptyHardwareZoneId()
    {
        Assert.Throws<ArgumentException>(() =>
            Zone.Register(
                Guid.NewGuid(),
                " ",
                "Garden",
                DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Register_ShouldRejectEmptyName()
    {
        Assert.Throws<ArgumentException>(() =>
            Zone.Register(
                Guid.NewGuid(),
                "ZONE-01",
                " ",
                DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Disable_ShouldDisableZone()
    {
        var zone = CreateZone();

        zone.Disable();

        Assert.False(zone.IsEnabled);
    }

    [Fact]
    public void Enable_ShouldEnablePreviouslyDisabledZone()
    {
        var zone = CreateZone();

        zone.Disable();
        zone.Enable();

        Assert.True(zone.IsEnabled);
    }

    [Fact]
    public void UpdateName_ShouldUpdateZoneName()
    {
        var zone = CreateZone();

        zone.UpdateName("Kitchen");

        Assert.Equal("Kitchen", zone.Name);
    }

    [Fact]
    public void UpdateName_ShouldRejectEmptyName()
    {
        var zone = CreateZone();

        Assert.Throws<ArgumentException>(() =>
            zone.UpdateName(" "));
    }

    private static Zone CreateZone()
    {
        return Zone.Register(
            Guid.NewGuid(),
            "ZONE-01",
            "Garden",
            DateTimeOffset.UtcNow);
    }
}