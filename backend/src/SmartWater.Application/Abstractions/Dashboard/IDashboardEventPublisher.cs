using SmartWater.Application.Dashboard.Events;

namespace SmartWater.Application.Abstractions.Dashboard;


public interface IDashboardEventPublisher
{
    Task PublishTelemetryRecordedAsync(
        TelemetryRecordedEvent notification,
        CancellationToken cancellationToken);
}