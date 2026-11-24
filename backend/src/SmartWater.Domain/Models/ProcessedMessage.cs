namespace SmartWater.Application.Models;

public sealed class ProcessedMessage
{
    public Guid MessageId { get; private set; }

    public Guid DeviceId { get; private set; }

    public Guid ZoneId { get; private set; }

    public string MessageType { get; private set; } = null!;

    public DateTimeOffset ProcessedAt { get; private set; }

    private ProcessedMessage() { }

    private ProcessedMessage(
        Guid messageId,
        Guid deviceId,
        Guid zoneId,
        string messageType,
        DateTimeOffset processedAt)
    {
        MessageId = messageId;
        DeviceId = deviceId;
        ZoneId = zoneId;
        MessageType = messageType;
        ProcessedAt = processedAt;
    }

    public static ProcessedMessage Create(
        Guid messageId,
        Guid deviceId,
        Guid zoneId,
        string messageType,
        DateTimeOffset processedAt)
    {
        if (messageId == Guid.Empty)
            throw new ArgumentException(
                "Message ID cannot be empty.",
                nameof(messageId));

        if (deviceId == Guid.Empty)
            throw new ArgumentException(
                "Device ID cannot be empty.",
                nameof(deviceId));
        
        if (string.IsNullOrWhiteSpace(messageType))
            throw new ArgumentException(
                "Message type cannot be empty.",
                nameof(messageType));

        if (zoneId == Guid.Empty)
            throw new ArgumentException(
                "Zone ID cannot be empty.",
                nameof(zoneId));

        if (processedAt == default)
            throw new ArgumentException(
                "Processed timestamp cannot be empty.",
                nameof(processedAt));

        return new ProcessedMessage(
            messageId,
            deviceId,
            zoneId,
            messageType,
            processedAt);
    }
}


public static class ProcessedMessageTypes
{
    public const string DeviceState = "DeviceState";
    public const string LeakEvent = "LeakEvent";
    public const string Telemetry = "Telemetry";
    public const string CommandAcknowledgment = "CommandAcknowledgment";
}