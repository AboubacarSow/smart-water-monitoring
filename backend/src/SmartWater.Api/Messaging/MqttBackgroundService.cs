using System.Text.Json;
using ConduitR.Abstractions;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;
using MQTTnet;
using MQTTnet.Formatter;
using MQTTnet.Protocol;
using SmartWater.Application.Messaging.Contracts;
using SmartWater.Application.Telemetry.Recording;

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
        IServiceScopeFactory scopeFactory)
    {
        _options = options.Value;
        _logger = logger;
        _scopeFactory = scopeFactory;

        var factory = new MqttClientFactory();
        _client = factory.CreateMqttClient();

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

    private async Task HandleMessageAsync(
    MqttApplicationMessageReceivedEventArgs args)
    {
        var message = args.ApplicationMessage;
        var topic = message.Topic;
        var payload = message.ConvertPayloadToString();

        try
        {
            var segments = topic.Split('/');

            if (segments.Length != 5 ||
                segments[0] != "smartwater" ||
                segments[1] != "v1" ||
                segments[2] != "devices" ||
                segments[4] != "telemetry")
            {
                _logger.LogWarning(
                    "Unexpected MQTT telemetry topic: {Topic}",
                    topic);

                return;
            }

            var telemetry =
                JsonSerializer.Deserialize<DeviceTelemetryMessage>(
                    payload,
                    JsonOptions);

            if (telemetry is null)
            {
                _logger.LogWarning(
                    "Empty telemetry payload received from {Topic}",
                    topic);

                return;
            }

            // The device identifier in the topic and payload
            // must identify the same device.
            if (!string.Equals(
                    segments[3],
                    telemetry.DeviceId,
                    StringComparison.Ordinal))
            {
                _logger.LogWarning(
                    "MQTT topic and payload device identifiers do not match.");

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
        catch (JsonException exception)
        {
            _logger.LogWarning(
                exception,
                "Invalid telemetry JSON received on {Topic}",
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

    public override void Dispose()
    {
        _client.Dispose();
        base.Dispose();
    }
}