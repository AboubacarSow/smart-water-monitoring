namespace SmartWater.Application.Models;

public static class ProcessedMessageTypes
{
    public const string DeviceState = "DeviceState";
    public const string LeakEvent = "LeakEvent";
    public const string Telemetry = "Telemetry";
    public const string CommandAcknowledgment = "CommandAcknowledgment";
    public const string Availability = "Availability";
}