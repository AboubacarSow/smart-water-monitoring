using SmartWater.Application.Abstractions.Dashboard;
using SmartWater.Application.Dashboard.Events;
using SmartWater.Domain.Enums;

namespace SmartWater.Application.Devices.Heartbeat;

/// <summary>
/// Records that the backend heard from a device. Liveness uses the server
/// clock, so a wrong device clock cannot make a device look alive or silent.
/// </summary>
public sealed record RecordDeviceContactCommand(string DeviceHardwareId)
    : IRequest<RecordDeviceContactResult>;

public sealed record RecordDeviceContactResult(bool DeviceFound);

public sealed class RecordDeviceContactHandler(
    IApplicationDbContext dbContext,
    IDashboardEventPublisher dashboardEventPublisher,
    TimeProvider timeProvider)
    : IRequestHandler<RecordDeviceContactCommand, RecordDeviceContactResult>
{
    public async ValueTask<RecordDeviceContactResult> Handle(
        RecordDeviceContactCommand request,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        // One atomic statement, so it cannot interleave with the offline check.
        var updated = await dbContext.Devices
            .Where(x => x.HardwareId == request.DeviceHardwareId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(x => x.Status, DeviceStatus.Online)
                    .SetProperty(x => x.LastSeenAt, (DateTimeOffset?)now),
                cancellationToken);

        if (updated == 0)
            return new RecordDeviceContactResult(false);

        await dashboardEventPublisher.PublishDeviceStatusRecordedAsync(
            new DeviceStatusRecordedEvent(
                request.DeviceHardwareId,
                DeviceStatus.Online,
                now),
            cancellationToken);

        return new RecordDeviceContactResult(true);
    }
}
