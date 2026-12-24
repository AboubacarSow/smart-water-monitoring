using Microsoft.EntityFrameworkCore;
using Moq;
using SmartWater.Application.Abstractions.Dashboard;
using SmartWater.Application.Dashboard.Events;
using SmartWater.Application.Devices.Heartbeat;
using SmartWater.Domain.Entities;
using SmartWater.Domain.Enums;
using SmartWater.Tests.Infrastructure;

namespace SmartWater.Tests.Application.Devices.Heartbeat;

public class DeviceHeartbeatTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 11, 24, 12, 0, 0, TimeSpan.Zero);

    private readonly Mock<IDashboardEventPublisher> _publisher = new();

    [Fact]
    public async Task Contact_MarksDeviceOnline_WithServerTime_AndNotifies()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await AddDeviceAsync(database.DbContext, null);

        var result = await new RecordDeviceContactHandler(
                database.DbContext, _publisher.Object, new FixedTimeProvider(Now))
            .Handle(new RecordDeviceContactCommand("esp"), default);

        Assert.True(result.DeviceFound);
        var device = await database.DbContext.Devices.AsNoTracking().SingleAsync();
        Assert.Equal(DeviceStatus.Online, device.Status);
        Assert.Equal(Now, device.LastSeenAt);
        VerifyPublished(DeviceStatus.Online, Now, Times.Once());
    }

    [Fact]
    public async Task Contact_FromUnknownDevice_NotifiesNobody()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var result = await new RecordDeviceContactHandler(
                database.DbContext, _publisher.Object, new FixedTimeProvider(Now))
            .Handle(new RecordDeviceContactCommand("esp"), default);

        Assert.False(result.DeviceFound);
        _publisher.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(44, DeviceStatus.Online)]
    [InlineData(45, DeviceStatus.Offline)]
    public async Task Check_MarksOnlySilentDevicesOffline(
        int silentSeconds,
        DeviceStatus expected)
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var lastSeen = Now.AddSeconds(-silentSeconds);
        await AddDeviceAsync(database.DbContext, lastSeen);
        var handler = new MarkSilentDevicesOfflineHandler(
            database.DbContext, _publisher.Object, new FixedTimeProvider(Now));
        var command =
            new MarkSilentDevicesOfflineCommand(TimeSpan.FromSeconds(45));

        await handler.Handle(command, default);
        await handler.Handle(command, default);

        var device = await database.DbContext.Devices.AsNoTracking().SingleAsync();
        Assert.Equal(expected, device.Status);
        Assert.Equal(lastSeen, device.LastSeenAt);
        VerifyPublished(
            DeviceStatus.Offline,
            lastSeen,
            expected == DeviceStatus.Offline ? Times.Once() : Times.Never());
    }

    private static async Task AddDeviceAsync(
        TestApplicationDbContext context,
        DateTimeOffset? lastSeen)
    {
        var device = Device.Register("esp", "Device", Now.AddDays(-1));
        if (lastSeen.HasValue)
            device.MarkSeen(lastSeen.Value);
        context.Devices.Add(device);
        await context.SaveChangesAsync();
    }

    private void VerifyPublished(
        DeviceStatus status,
        DateTimeOffset lastSeen,
        Times times) =>
        _publisher.Verify(
            x => x.PublishDeviceStatusRecordedAsync(
                new DeviceStatusRecordedEvent("esp", status, lastSeen),
                It.IsAny<CancellationToken>()),
            times);
}
