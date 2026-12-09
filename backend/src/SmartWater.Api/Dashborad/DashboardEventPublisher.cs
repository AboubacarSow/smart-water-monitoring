using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using SmartWater.Api.Hubs;
using SmartWater.Application.Abstractions.Dashboard;
using SmartWater.Application.Dashboard.Events;

namespace SmartWater.Api.Dashboard;

public sealed class DashboardEventPublisher
    : IDashboardEventPublisher
{
    private readonly IHubContext<DashboardHub> _hubContext;
    private readonly ILogger<DashboardEventPublisher> _logger;

    public DashboardEventPublisher(
        IHubContext<DashboardHub> hubContext,
        ILogger<DashboardEventPublisher> logger)
    {
        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task PublishTelemetryRecordedAsync(
        TelemetryRecordedEvent notification,
        CancellationToken cancellationToken)
    {
        try
        {
            await _hubContext.Clients.All.SendAsync(
                "TelemetryRecorded",
                notification,
                cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Failed to publish telemetry notification to the dashboard. MeasurementId: {MeasurementId}",
                notification.MeasurementId);
        }
    }
}