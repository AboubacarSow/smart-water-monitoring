using SmartWater.Application.Abstractions.Dashboard;
using SmartWater.Application.Dashboard.Events;
using SmartWater.Domain.Enums;

namespace SmartWater.Application.Devices.Heartbeat;

/// <summary>
/// Marks online devices offline when nothing was received from them
/// for longer than <paramref name="OfflineAfter"/>.
/// </summary>
public sealed record MarkSilentDevicesOfflineCommand(TimeSpan OfflineAfter)
    : IRequest<MarkSilentDevicesOfflineResult>;

public sealed record MarkSilentDevicesOfflineResult(
    IReadOnlyList<string> DeviceHardwareIds);

public sealed class MarkSilentDevicesOfflineHandler(
    IApplicationDbContext dbContext,
    IDashboardEventPublisher dashboardEventPublisher,
    TimeProvider timeProvider)
    : IRequestHandler<
        MarkSilentDevicesOfflineCommand,
        MarkSilentDevicesOfflineResult>
{
    public async ValueTask<MarkSilentDevicesOfflineResult> Handle(
        MarkSilentDevicesOfflineCommand request,
        CancellationToken cancellationToken)
    {
        var cutoff = timeProvider.GetUtcNow() - request.OfflineAfter;

        var onlineDevices = await dbContext.Devices
            .AsNoTracking()
            .Where(x => x.Status == DeviceStatus.Online)
            .Select(x => new { x.Id, x.HardwareId, x.LastSeenAt })
            .ToListAsync(cancellationToken);

        var markedOffline = new List<string>();

        foreach (var device in onlineDevices
            .Where(x => x.LastSeenAt is null || x.LastSeenAt <= cutoff))
        {
            // Matching the LastSeenAt read above makes this a no-op when the
            // device was heard from in the meantime.
            var updated = await dbContext.Devices
                .Where(x => x.Id == device.Id &&
                            x.Status == DeviceStatus.Online &&
                            x.LastSeenAt == device.LastSeenAt)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(
                        x => x.Status, DeviceStatus.Offline),
                    cancellationToken);

            if (updated == 0)
                continue;

            markedOffline.Add(device.HardwareId);

            await dashboardEventPublisher.PublishDeviceStatusRecordedAsync(
                new DeviceStatusRecordedEvent(
                    device.HardwareId,
                    DeviceStatus.Offline,
                    device.LastSeenAt),
                cancellationToken);
        }

        return new MarkSilentDevicesOfflineResult(markedOffline);
    }
}
