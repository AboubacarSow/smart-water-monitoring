using ConduitR.Abstractions;
using Microsoft.Extensions.Options;
using SmartWater.Application.Devices.Heartbeat;

namespace SmartWater.Api.BackgroundServices;

public sealed class DeviceHeartbeatOptions
{
    public const string SectionName = "DeviceHeartbeat";

    /// <summary>Silence after which a device is marked offline.</summary>
    public int OfflineAfterSeconds { get; set; } = 45;

    /// <summary>How often silent devices are looked for.</summary>
    public int CheckIntervalSeconds { get; set; } = 5;
}

public sealed class DeviceHeartbeatMonitor(
    IServiceScopeFactory scopeFactory,
    IOptions<DeviceHeartbeatOptions> options,
    ILogger<DeviceHeartbeatMonitor> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var offlineAfter =
            TimeSpan.FromSeconds(options.Value.OfflineAfterSeconds);
        var checkInterval =
            TimeSpan.FromSeconds(options.Value.CheckIntervalSeconds);

        try
        {
            // After a backend restart, give devices one full window to report
            // before treating the backend's own downtime as their silence.
            await Task.Delay(offlineAfter, stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                await CheckAsync(offlineAfter, stoppingToken);
                await Task.Delay(checkInterval, stoppingToken);
            }
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task CheckAsync(
        TimeSpan offlineAfter,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var mediator = scope.ServiceProvider
                .GetRequiredService<IMediator>();

            var result = await mediator.Send(
                new MarkSilentDevicesOfflineCommand(offlineAfter),
                cancellationToken);

            foreach (var hardwareId in result.DeviceHardwareIds)
            {
                logger.LogWarning(
                    "Device {DeviceId} marked offline: nothing received for {Seconds} seconds.",
                    hardwareId,
                    offlineAfter.TotalSeconds);
            }
        }
        catch (Exception exception)
            when (exception is not OperationCanceledException ||
                  !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "Device heartbeat check failed.");
        }
    }
}
