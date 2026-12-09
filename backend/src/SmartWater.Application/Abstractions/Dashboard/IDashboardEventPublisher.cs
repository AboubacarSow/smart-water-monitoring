using SmartWater.Application.Dashboard;

namespace SmartWater.Application.Abstractions.Dashboard;


public interface IDashboardEventPublisher
{
    Task PublishTelemetryRecordedAsync(
        TelemetryRecordedEvent notification,
        CancellationToken cancellationToken);
}