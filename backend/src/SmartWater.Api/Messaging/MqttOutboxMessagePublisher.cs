using Microsoft.Extensions.Logging;
using MQTTnet;
using MQTTnet.Protocol;
using SmartWater.Application.Models;

namespace SmartWater.Api.Messaging;

public sealed class MqttOutboxMessagePublisher
    : IOutboxMessagePublisher
{
    private readonly IMqttClient _mqttClient;
    private readonly ILogger<MqttOutboxMessagePublisher> _logger;

    public MqttOutboxMessagePublisher(
        IMqttClient mqttClient,
        ILogger<MqttOutboxMessagePublisher> logger)
    {
        _mqttClient = mqttClient;
        _logger = logger;
    }

    public async Task PublishAsync(
        OutboxMessage message,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (!_mqttClient.IsConnected)
        {
            throw new InvalidOperationException(
                "Cannot publish outbox message because MQTT client is disconnected.");
        }

        if (string.IsNullOrWhiteSpace(message.Topic))
        {
            throw new InvalidOperationException(
                $"Outbox message {message.Id} has an invalid topic.");
        }

        if (string.IsNullOrWhiteSpace(message.Payload))
        {
            throw new InvalidOperationException(
                $"Outbox message {message.Id} has an empty payload.");
        }

        if (message.QualityOfService is < 0 or > 2)
        {
            throw new InvalidOperationException(
                $"Outbox message {message.Id} has an invalid QoS value.");
        }

        var mqttMessage = new MqttApplicationMessageBuilder()
            .WithTopic(message.Topic)
            .WithPayload(message.Payload)
            .WithQualityOfServiceLevel(
                (MqttQualityOfServiceLevel)message.QualityOfService)
            .WithRetainFlag(false)
            .Build();

        var result = await _mqttClient.PublishAsync(
            mqttMessage,
            cancellationToken);

       

        if (result.ReasonCode != MqttClientPublishReasonCode.Success &&
            result.ReasonCode != MqttClientPublishReasonCode.NoMatchingSubscribers)
        {
            throw new InvalidOperationException(
                $"MQTT broker rejected outbox message {message.Id}. " +
                $"Reason: {result.ReasonCode}");
        }

        _logger.LogInformation(
            "Outbox message published. MessageId: {MessageId}, Type: {Type}, Topic: {Topic}, QoS: {QoS}",
            message.Id,
            message.Type,
            message.Topic,
            message.QualityOfService);
    }
}
