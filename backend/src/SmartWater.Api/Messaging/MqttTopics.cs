namespace SmartWater.Api.Messaging;

public static class MqttTopics
{
    public const string DeviceTopicPrefix =
        "smartwater/v1/devices";

    public const string Telemetry =
        $"{DeviceTopicPrefix}/+/telemetry";

    public const string Events =
        $"{DeviceTopicPrefix}/+/events";

    public const string State =
        $"{DeviceTopicPrefix}/+/state";

    public const string CommandAcknowledgments =
        $"{DeviceTopicPrefix}/+/commands/ack";

    public const string Availability =
        $"{DeviceTopicPrefix}/+/availability";

    public static string Commands(string deviceId) =>
        $"{DeviceTopicPrefix}/{deviceId}/commands";
}