using SmartWater.Domain.Entities;
using SmartWater.Domain.Enums;

namespace SmartWater.Tests.Domain;

public class DeviceTests
{
    [Fact]
    public void Register_ShouldCreateOfflineDevice()
    {
        var now = DateTimeOffset.UtcNow;

        var device = Device.Register(
            "ESP32-001",
            "Main Controller",
            now);

        Assert.NotEqual(Guid.Empty, device.Id);
        Assert.Equal("ESP32-001", device.HardwareId);
        Assert.Equal("Main Controller", device.Name);
        Assert.Equal(DeviceStatus.Offline, device.Status);
        Assert.Null(device.LastSeenAt);
        Assert.Equal(now, device.CreatedAt);
    }

    [Fact]
    public void Register_ShouldRejectEmptyHardwareId()
    {
        Assert.Throws<ArgumentException>(() =>
            Device.Register(
                " ",
                "Main Controller",
                DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Register_ShouldRejectEmptyName()
    {
        Assert.Throws<ArgumentException>(() =>
            Device.Register(
                "ESP32-001",
                " ",
                DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Register_ShouldTrimHardwareIdAndName()
    {
        var device = Device.Register(
            " ESP32-001 ",
            " Main Controller ",
            DateTimeOffset.UtcNow);

        Assert.Equal("ESP32-001", device.HardwareId);
        Assert.Equal("Main Controller", device.Name);
    }

    [Fact]
    public void MarkSeen_ShouldSetDeviceOnline()
    {
        var now = DateTimeOffset.UtcNow;
        var device = CreateDevice();

        device.MarkSeen(now, "1.0.0");

        Assert.Equal(DeviceStatus.Online, device.Status);
        Assert.Equal(now, device.LastSeenAt);
        Assert.Equal("1.0.0", device.FirmwareVersion);
    }

    [Fact]
    public void MarkSeen_ShouldIgnoreOlderTimestamp()
    {
        var device = CreateDevice();
        var firstSeen = DateTimeOffset.UtcNow;

        device.MarkSeen(firstSeen, "1.0.0");
        Assert.Throws<InvalidOperationException>(
            () => device.MarkSeen(firstSeen.AddMinutes(-1), "0.9.0"));

        Assert.Equal(firstSeen, device.LastSeenAt);
        Assert.Equal("1.0.0", device.FirmwareVersion);
    }

    [Fact]
    public void MarkOffline_ShouldSetDeviceOffline()
    {
        var device = CreateDevice();

        device.MarkSeen(DateTimeOffset.UtcNow);
        device.MarkOffline(DateTimeOffset.UtcNow.AddMinutes(1));

        Assert.Equal(DeviceStatus.Offline, device.Status);
    }

    [Fact]
    public void UpdateName_ShouldRejectEmptyName()
    {
        var device = CreateDevice();

        Assert.Throws<ArgumentException>(() =>
            device.UpdateName(" "));
    }

    [Fact]
    public void UpdateName_ShouldUpdateName()
    {
        var device = CreateDevice();

        device.UpdateName("Secondary Controller");

        Assert.Equal("Secondary Controller", device.Name);
    }

    private static Device CreateDevice()
    {
        return Device.Register(
            "ESP32-001",
            "Main Controller",
            DateTimeOffset.UtcNow);
    }
}
