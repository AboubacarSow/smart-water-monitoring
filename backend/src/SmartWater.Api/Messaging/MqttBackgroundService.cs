using System.Text.Json;
using ConduitR.Abstractions;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;
using MQTTnet;
using MQTTnet.Formatter;
using MQTTnet.Protocol;
using SmartWater.Application.Devices.Availability;
using SmartWater.Application.Devices.Heartbeat;
using SmartWater.Application.LeakEvents.Recording;
using SmartWater.Application.Messaging.Contracts;
using SmartWater.Application.Telemetry.Recording;
using SmartWater.Application.ValveCommands.Acknowledgments;
using SmartWater.Application.ValveStates.Recording;
using SmartWater.Domain.Enums;
using SmartWater.Domain.Models;

namespace SmartWater.Api.Messaging;

public sealed class MqttBackgroundService : BackgroundService
{
    private readonly MqttOptions _options;
    private readonly ILogger<MqttBackgroundService> _logger;
    private readonly IServiceScopeFactory _scopeFactory;
    private static readonly JsonSerializerOptions JsonOptions =
    new(JsonSerializerDefaults.Web);

    private readonly IMqttClient _client;

    public MqttBackgroundService(
        IOptions<MqttOptions> options,
        ILogger<MqttBackgroundService> logger,
        IServiceScopeFactory scopeFactory,
        IMqttClient client)
    {
        _options = options.Value;
        _logger = logger;
        _scopeFactory = scopeFactory;
        _client = client;

        _client.ApplicationMessageReceivedAsync += HandleMessageAsync;

        _client.DisconnectedAsync += args =>
        {
            _logger.LogWarning(
                "MQTT disconnected. Reason: {Reason}. Error: {Error}",
                args.Reason,
                args.Exception?.Message);

            return Task.CompletedTask;
        };
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        var retryDelay = TimeSpan.FromSeconds(2);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!_client.IsConnected)
                {
                    await ConnectAsync(stoppingToken);

                    retryDelay = TimeSpan.FromSeconds(2);
                }

                await Task.Delay(
                    TimeSpan.FromSeconds(1),
                    stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "MQTT connection or subscription failed.");

                await Task.Delay(retryDelay, stoppingToken);

                retryDelay = TimeSpan.FromSeconds(
                    Math.Min(retryDelay.TotalSeconds * 2, 60));
            }
        }
    }

    private async Task ConnectAsync(
        CancellationToken cancellationToken)
    {
        var clientOptions = new MqttClientOptionsBuilder()
            .WithTcpServer(_options.Host, _options.Port)
            .WithClientId(_options.ClientId)
            .WithProtocolVersion(MqttProtocolVersion.V500)
            .WithKeepAlivePeriod(TimeSpan.FromSeconds(30))
            .WithCleanStart()
            .Build();

        _logger.LogInformation(
            "Connecting to MQTT broker at {Host}:{Port}",
            _options.Host,
            _options.Port);

        var result = await _client.ConnectAsync(
            clientOptions,
            cancellationToken);

        _logger.LogInformation(
            "Connected to MQTT broker. Result: {Result}",
            result.ResultCode);

        await SubscribeAsync(cancellationToken);
    }

    private async Task SubscribeAsync(
        CancellationToken cancellationToken)
    {
        var factory = new MqttClientFactory();

        var subscribeOptions = factory
            .CreateSubscribeOptionsBuilder()
            .WithTopicFilter(filter => filter
                .WithTopic(MqttTopics.Telemetry)
                .WithQualityOfServiceLevel(
                    MqttQualityOfServiceLevel.AtLeastOnce))
            .WithTopicFilter(filter => filter
                .WithTopic(MqttTopics.Events)
                .WithQualityOfServiceLevel(
                    MqttQualityOfServiceLevel.AtLeastOnce))
            .WithTopicFilter(filter => filter
                .WithTopic(MqttTopics.State)
                .WithQualityOfServiceLevel(
                    MqttQualityOfServiceLevel.AtLeastOnce))
            .WithTopicFilter(filter => filter
                .WithTopic(MqttTopics.CommandAcknowledgments)
                .WithQualityOfServiceLevel(
                    MqttQualityOfServiceLevel.AtLeastOnce))
            .WithTopicFilter(filter => filter
                .WithTopic(MqttTopics.Availability)
                .WithQualityOfServiceLevel(
                    MqttQualityOfServiceLevel.AtLeastOnce))
            .Build();

        var result = await _client.SubscribeAsync(
            subscribeOptions,
            cancellationToken);

        foreach (var item in result.Items)
        {
            _logger.LogInformation(
                "MQTT subscription: {Topic}, result: {Result}",
                item.TopicFilter.Topic,
                item.ResultCode);
        }
    }

    public override async Task StopAsync(
        CancellationToken cancellationToken)
    {
        if (_client.IsConnected)
        {
            await _client.DisconnectAsync(
                cancellationToken: cancellationToken);
        }

        await base.StopAsync(cancellationToken);
    }

    private Task HandleMessageAsync(
        MqttApplicationMessageReceivedEventArgs args)
    {
        return HandleMessageAsync(
            args.ApplicationMessage.Topic,
            args.ApplicationMessage.ConvertPayloadToString());
    }

    internal async Task HandleMessageAsync(
        string topic,
        string payload)
    {
        try
        {
            var segments = topic.Split('/');

            if (segments.Length < 5 ||
                segments[0] != "smartwater" ||
                segments[1] != "v1" ||
                segments[2] != "devices")
            {
                _logger.LogWarning(
                    "Unexpected MQTT topic: {Topic}",
                    topic);

                return;
            }

            var topicDeviceId = segments[3];

            // Any message proves the device is alive. Availability is handled
            // on its own because it can also announce a shutdown.
            if (segments[4] is "telemetry" or "state" or "events" or "commands")
                await RecordDeviceContactAsync(topicDeviceId);

            switch (segments[4])
            {
                case "telemetry":
                    await HandleTelemetryAsync(topicDeviceId, payload);
                    break;

                case "state":
                    await HandleDeviceStateAsync(topicDeviceId, payload);
                    break;

                case "events":
                    await HandleDeviceEventAsync(topicDeviceId, payload);
                    break;

                case "availability":
                    await HandleDeviceAvailabilityAsync(topicDeviceId, payload);
                    break;

                case "commands":
                    await HandleValveCommandAcknowledgmentAsync(topicDeviceId,payload);
                    break;

                default:
                    _logger.LogWarning(
                        "Unsupported MQTT message type on topic: {Topic}",
                        topic);
                    break;
            }
        }
        catch (JsonException exception)
        {
            _logger.LogWarning(
                exception,
                "Invalid MQTT JSON received on {Topic}",
                topic);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Failed to process MQTT message on {Topic}",
                topic);
        }
    }



    private async Task RecordDeviceContactAsync(string deviceId)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            await scope.ServiceProvider
                .GetRequiredService<IMediator>()
                .Send(
                    new RecordDeviceContactCommand(deviceId),
                    CancellationToken.None);
        }
        catch (Exception exception)
        {
            // Liveness tracking must never block the message itself.
            _logger.LogError(
                exception,
                "Failed to record contact from {DeviceId}.",
                deviceId);
        }
    }

    public override void Dispose()
    {
        _client.Dispose();
        base.Dispose();
    }


    private async Task HandleTelemetryAsync(
    string topicDeviceId,
    string payload)
    {
        var telemetry =
            JsonSerializer.Deserialize<DeviceTelemetryMessage>(
                payload,
                JsonOptions);

        if (telemetry is null)
        {
            _logger.LogWarning("Empty telemetry payload received.");
            return;
        }

        if (telemetry.SchemaVersion != 1 ||
            telemetry.MessageId == Guid.Empty ||
            string.IsNullOrWhiteSpace(telemetry.DeviceId) ||
            string.IsNullOrWhiteSpace(telemetry.ZoneId) ||
            telemetry.Measurements is null)
        {
            _logger.LogWarning(
                "Invalid telemetry message received from {DeviceId}",
                topicDeviceId);
            return;
        }

        if (!string.Equals(
                topicDeviceId,
                telemetry.DeviceId,
                StringComparison.Ordinal))
        {
            _logger.LogWarning(
                "MQTT topic and telemetry payload device identifiers do not match.");
            return;
        }

        using var scope = _scopeFactory.CreateScope();

        var mediator = scope.ServiceProvider
            .GetRequiredService<IMediator>();

        var command = new RecordTelemetryCommand(
            telemetry.MessageId,
            telemetry.DeviceId,
            telemetry.ZoneId,
            telemetry.Measurements.FlowRateLitersPerMinute,
            telemetry.Measurements.TotalVolumeLiters,
            telemetry.OccurredAt);

        var result = await mediator.Send(command);

        _logger.LogInformation(
            "Telemetry processed. Device: {DeviceId}, Zone: {ZoneId}, Status: {Status}",
            telemetry.DeviceId,
            telemetry.ZoneId,
            result.Status);
    }

    private async Task HandleValveCommandAcknowledgmentAsync(
     string topicDeviceId,
     string payload)
    {
        var message =
            JsonSerializer.Deserialize<ValveCommandAcknowledgmentMessage>(
                payload,
                JsonOptions);

        if (message is null ||
            message.SchemaVersion != 1 ||
            message.MessageId == Guid.Empty ||
            message.CommandId == Guid.Empty ||
            string.IsNullOrWhiteSpace(message.DeviceId) ||
            message.OccurredAt == default ||
            string.IsNullOrWhiteSpace(message.Status))
        {
            _logger.LogWarning(
                "Invalid valve command acknowledgment received from {DeviceId}.",
                topicDeviceId);

            return;
        }

        if (!string.Equals(
            topicDeviceId,
            message.DeviceId,
            StringComparison.Ordinal))
        {
            _logger.LogWarning(
                "Device ID mismatch. Topic: {TopicDeviceId}, Payload: {PayloadDeviceId}.",
                topicDeviceId,
                message.DeviceId);

            return;
        }

        if (!Enum.TryParse<ValveCommandStatus>(
            message.Status,
            ignoreCase: false,
            out var status) ||
            status is not ValveCommandStatus.Acknowledged
                and not ValveCommandStatus.Executed
                and not ValveCommandStatus.Failed)
        {
            _logger.LogWarning(
                "Invalid valve command acknowledgment status: {Status}.",
                message.Status);

            return;
        }

        if (status == ValveCommandStatus.Failed &&
            string.IsNullOrWhiteSpace(message.Reason))
        {
            _logger.LogWarning(
                "Failed command acknowledgment must include a reason. Command: {CommandId}",
                message.CommandId);

            return;
        }

        using var scope = _scopeFactory.CreateScope();

        var mediator = scope.ServiceProvider
            .GetRequiredService<IMediator>();

        var command = new RecordValveCommandAcknowledgmentCommand(
            message.MessageId,
            message.CommandId,
            message.DeviceId,
            status,
            message.Reason,
            message.OccurredAt);

        var result = await mediator.Send(
            command,
            CancellationToken.None);

        _logger.LogInformation(
            "Valve command acknowledgment processed. " +
            "Device: {DeviceId}, Command: {CommandId}, " +
            "Acknowledgment: {AcknowledgmentStatus}, Result: {Result}",
            message.DeviceId,
            message.CommandId,
            status,
            result.Status);
    }

    private async Task HandleDeviceAvailabilityAsync(
    string topicDeviceId,
    string payload)
    {
        var message = JsonSerializer.Deserialize<DeviceAvailabilityMessage>(
            payload,
            JsonOptions);

        if (message is null ||
            message.SchemaVersion != 1 ||
            message.MessageId == Guid.Empty ||
            string.IsNullOrWhiteSpace(message.DeviceId) ||
            message.OccurredAt == default ||
            string.IsNullOrWhiteSpace(message.Status))
        {
            _logger.LogWarning("Invalid device availability message.");
            return;
        }

        if (!string.Equals(
            topicDeviceId,
            message.DeviceId,
            StringComparison.Ordinal))
        {
            _logger.LogWarning(
                "Device ID mismatch. Topic: {TopicDeviceId}, Payload: {PayloadDeviceId}.",
                topicDeviceId,
                message.DeviceId);
            return;
        }

        if (!Enum.TryParse<DeviceStatus>(
                message.Status,
                true,
                out var status) ||
            !Enum.IsDefined(status) ||
            status == DeviceStatus.Unknown)
        {
            _logger.LogWarning(
                "Invalid device availability status: {Status}.",
                message.Status);
            return;
        }

        using var scope = _scopeFactory.CreateScope();

        var mediator = scope.ServiceProvider
            .GetRequiredService<IMediator>();

        var command = new RecordAvailabilityCommand(
            message.DeviceId,
            message.MessageId,
            message.OccurredAt,
            status);

        var result = await mediator.Send(
            command,
            CancellationToken.None);

        _logger.LogInformation(
            "Device availability processed. Device: {DeviceId}, " +
            "Status: {DeviceStatus}, Result: {Result}",
            message.DeviceId,
            status,
            result.Status);

        // After the handler, so the server clock wins over the device clock.
        if (status == DeviceStatus.Online)
            await RecordDeviceContactAsync(topicDeviceId);
    }

    private async Task HandleDeviceStateAsync(
    string topicDeviceId,
    string payload)
    {
        var stateMessage =
            JsonSerializer.Deserialize<DeviceStateMessage>(
                payload,
                JsonOptions);

        if (stateMessage is null)
        {
            _logger.LogWarning("Empty device state payload received.");
            return;
        }

        if (stateMessage.SchemaVersion != 1 ||
            stateMessage.MessageId == Guid.Empty ||
            string.IsNullOrWhiteSpace(stateMessage.DeviceId) ||
            string.IsNullOrWhiteSpace(stateMessage.ZoneId) ||
            stateMessage.OccurredAt == default)
        {
            _logger.LogWarning(
                "Invalid device state message received from {DeviceId}",
                topicDeviceId);
            return;
        }

        if (!string.Equals(
                topicDeviceId,
                stateMessage.DeviceId,
                StringComparison.Ordinal))
        {
            _logger.LogWarning(
                "MQTT topic and state payload device identifiers do not match.");
            return;
        }

        if (!Enum.TryParse<ValveState>(
                stateMessage.ValveState,
                ignoreCase: true,
                out var reportedState) ||
            reportedState is not ValveState.Open and not ValveState.Closed)
        {
            _logger.LogWarning(
                "Invalid valve state '{ValveState}' received from {DeviceId}",
                stateMessage.ValveState,
                stateMessage.DeviceId);
            return;
        }

        using var scope = _scopeFactory.CreateScope();

        var mediator = scope.ServiceProvider
            .GetRequiredService<IMediator>();

        var command = new RecordDeviceStateCommand(
            stateMessage.MessageId,
            stateMessage.DeviceId,
            stateMessage.ZoneId,
            reportedState,
            stateMessage.OccurredAt,
            ReadSafety(stateMessage));

        var result = await mediator.Send(command);

        _logger.LogInformation(
            "Device state processed. Device: {DeviceId}, Zone: {ZoneId}, State: {State}, Status: {Status}",
            stateMessage.DeviceId,
            stateMessage.ZoneId,
            reportedState,
            result.Status);
    }

    // Older firmware sends none of these fields; unknown values are dropped
    // so the valve state itself is still recorded.
    private static ZoneSafety? ReadSafety(DeviceStateMessage message) =>
        message.ZoneState is "Normal" or "LeakDetected" or "Closing"
            or "Lockout" or "SafeClosed" &&
        message.LeakStatus is "Unknown" or "Dry" or "Wet" or "Fault" &&
        message.ActuatorStatus is "Unknown" or "Healthy" or "Fault"
            ? new ZoneSafety(
                message.ZoneState,
                message.LeakStatus,
                message.ActuatorStatus,
                message.RecoveryPending)
            : null;

    private async Task HandleDeviceEventAsync(
    string topicDeviceId,
    string payload)
    {
        var eventMessage = JsonSerializer.Deserialize<DeviceEventMessage>(
            payload,
            JsonOptions);

        if (eventMessage is null)
        {
            _logger.LogWarning(
                "Received an empty device event message.");
            return;
        }

        if (eventMessage.SchemaVersion != 1 ||
            eventMessage.MessageId == Guid.Empty ||
            string.IsNullOrWhiteSpace(eventMessage.DeviceId) ||
            string.IsNullOrWhiteSpace(eventMessage.ZoneId) ||
            eventMessage.OccurredAt == default)
        {
            _logger.LogWarning(
                "Invalid device event message received from {DeviceId}.",
                topicDeviceId);
            return;
        }

        if (!string.Equals(
            topicDeviceId,
            eventMessage.DeviceId,
            StringComparison.Ordinal))
        {
            _logger.LogWarning(
                "Device ID mismatch. Topic: {TopicDeviceId}, Payload: {PayloadDeviceId}.",
                topicDeviceId,
                eventMessage.DeviceId);
            return;
        }

        var isLeakDetected = string.Equals(
            eventMessage.EventType,
            "LeakDetected",
            StringComparison.OrdinalIgnoreCase);
        var isLeakCleared = string.Equals(
            eventMessage.EventType,
            "LeakCleared",
            StringComparison.OrdinalIgnoreCase);
        if (!isLeakDetected && !isLeakCleared)
        {
            _logger.LogWarning(
                "Unsupported device event type: {EventType}.",
                eventMessage.EventType);
            return;
        }

        if (!Enum.TryParse<LeakDetectionSource>(
                eventMessage.Source,
                true,
                out var detectionSource) ||
            !Enum.IsDefined(detectionSource))
        {
            _logger.LogWarning(
                "Invalid leak detection source: {Source}.",
                eventMessage.Source);
            return;
        }

        if (isLeakCleared &&
            detectionSource != LeakDetectionSource.PhysicalSensor)
        {
            _logger.LogWarning(
                "Only a physical sensor can clear physical leak events.");
            return;
        }

        if (!Enum.TryParse<LeakSeverity>(
                eventMessage.Severity,
                true,
                out var severity) ||
            !Enum.IsDefined(severity))
        {
            _logger.LogWarning(
                "Invalid leak severity: {Severity}.",
                eventMessage.Severity);
            return;
        }

        using var scope = _scopeFactory.CreateScope();

        var mediator = scope.ServiceProvider
            .GetRequiredService<IMediator>();

        if (isLeakCleared)
        {
            var clearCommand = new ResolvePhysicalLeakEventsCommand(
                eventMessage.MessageId,
                eventMessage.DeviceId,
                eventMessage.ZoneId,
                eventMessage.OccurredAt);

            var clearResult = await mediator.Send(
                clearCommand,
                CancellationToken.None);

            _logger.LogInformation(
                "Physical leak clear processed. Device: {DeviceId}, Zone: {ZoneId}, Status: {Status}",
                eventMessage.DeviceId,
                eventMessage.ZoneId,
                clearResult.Status);
            return;
        }

        var command = new RecordLeakEventCommand(
            eventMessage.MessageId,
            eventMessage.DeviceId,
            eventMessage.ZoneId,
            detectionSource,
            severity,
            eventMessage.OccurredAt);

        var result = await mediator.Send(
            command,
            CancellationToken.None);

        _logger.LogInformation(
            "Leak event processed. Device: {DeviceId}, Zone: {ZoneId}, " +
            "Source: {Source}, Severity: {Severity}, Status: {Status}",
            eventMessage.DeviceId,
            eventMessage.ZoneId,
            detectionSource,
            severity,
            result.Status);
    }
}