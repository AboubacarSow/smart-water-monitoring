using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using SmartWater.Api.Hubs;
using SmartWater.Application.Abstractions.Dashboard;
using SmartWater.Application.Dashboard.Events;
using SmartWater.Application.LeakEvents.Dtos;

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

    public async Task PublishLeakEventRecordedAsync(
        LeakEventDto notification,
        CancellationToken cancellationToken)
    {
        try
        {
            await _hubContext.Clients.All.SendAsync(
                "LeakEventRecorded",
                notification,
                cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Failed to publish leak event notification to the dashboard. LeakEventId: {LeakEventId}",
                notification.Id);
        }
    }

    public async Task PublishValveStateRecordedAsync(
        ValveStateRecordedEvent notification,
        CancellationToken cancellationToken)
    {
        try
        {
            await _hubContext.Clients.All.SendAsync(
                "ValveStateRecorded",
                notification,
                cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Failed to publish valve state notification to the dashboard. Device: {DeviceHardwareId}, Zone: {ZoneHardwareId}",
                notification.DeviceHardwareId,
                notification.ZoneHardwareId);
        }
    }

    public async Task PublishDeviceStatusRecordedAsync(
        DeviceStatusRecordedEvent notification,
        CancellationToken cancellationToken)
    {
        try
        {
            await _hubContext.Clients.All.SendAsync(
                "DeviceStatusRecorded",
                notification,
                cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Failed to publish device status notification to the dashboard. Device: {DeviceHardwareId}",
                notification.DeviceHardwareId);
        }
    }
}
