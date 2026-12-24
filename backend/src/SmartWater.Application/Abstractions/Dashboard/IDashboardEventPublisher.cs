using SmartWater.Application.Dashboard.Events;
using SmartWater.Application.LeakEvents.Dtos;

namespace SmartWater.Application.Abstractions.Dashboard;


public interface IDashboardEventPublisher
{
    Task PublishTelemetryRecordedAsync(
        TelemetryRecordedEvent notification,
        CancellationToken cancellationToken);

    Task PublishLeakEventRecordedAsync(
        LeakEventDto notification,
        CancellationToken cancellationToken);

    Task PublishValveStateRecordedAsync(
        ValveStateRecordedEvent notification,
        CancellationToken cancellationToken);

    Task PublishDeviceStatusRecordedAsync(
        DeviceStatusRecordedEvent notification,
        CancellationToken cancellationToken);
}