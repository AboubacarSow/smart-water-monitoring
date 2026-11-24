namespace SmartWater.Domain.Entities;

public class Zone
{
    public Guid Id { get; private set; }

    public Guid DeviceId { get; private set; }

    public string HardwareZoneId { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public bool IsEnabled { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    private Zone()
    {
    }

    private Zone(
        Guid deviceId,
        string hardwareZoneId,
        string name,
        DateTimeOffset createdAt)
    {
        if (deviceId == Guid.Empty)
        {
            throw new ArgumentException(
                "Device ID cannot be empty.",
                nameof(deviceId));
        }

        Id = Guid.NewGuid();

        DeviceId = deviceId;

        HardwareZoneId = ValidateRequiredString(
            hardwareZoneId,
            nameof(hardwareZoneId));

        Name = ValidateRequiredString(
            name,
            nameof(name));

        CreatedAt = createdAt;
        IsEnabled = true;
    }

    public static Zone Register(
        Guid deviceId,
        string hardwareZoneId,
        string name,
        DateTimeOffset createdAt)
    {
        return new Zone(
            deviceId,
            hardwareZoneId,
            name,
            createdAt);
    }

    public void UpdateName(string name)
    {
        Name = ValidateRequiredString(name, nameof(name));
    }

    public void Enable()
    {
        IsEnabled = true;
    }

    public void Disable()
    {
        IsEnabled = false;
    }

    private static string ValidateRequiredString(
        string value,
        string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException(
                "Value cannot be empty.",
                parameterName);
        }

        return value.Trim();
    }
}