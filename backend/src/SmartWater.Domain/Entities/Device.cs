using SmartWater.Domain.Enums;

namespace SmartWater.Domain.Entities;

public class Device
{
    public Guid Id { get; private set; }

    public string HardwareId { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string? FirmwareVersion { get; private set; }

    public DeviceStatus Status { get; private set; }

    public DateTimeOffset? LastSeenAt { get; private set; }
    public DateTimeOffset? LastAvailabilityReportedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    private Device()
    {
    }

    private Device(
        string hardwareId,
        string name,
        DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid();

        HardwareId = ValidateRequiredString(
            hardwareId,
            nameof(hardwareId));

        Name = ValidateRequiredString(
            name,
            nameof(name));

        CreatedAt = createdAt;
        Status = DeviceStatus.Offline;
    }

    public static Device Register(
        string hardwareId,
        string name,
        DateTimeOffset createdAt)
    {
        return new Device(hardwareId, name, createdAt);
    }

    public void UpdateName(string name)
    {
        Name = ValidateRequiredString(name, nameof(name));
    }

    public void UpdateFirmwareVersion(string? firmwareVersion)
    {
        if (!string.IsNullOrWhiteSpace(firmwareVersion))
            FirmwareVersion = firmwareVersion.Trim();
    }

    public void MarkSeen(
        DateTimeOffset seenAt,
        string? firmwareVersion = null)
    {
        if (LastAvailabilityReportedAt.HasValue 
            && seenAt < LastAvailabilityReportedAt.Value)
        {
            throw new InvalidOperationException(
                "The last-availability-reported timestamp cannot move backwards.");
        }

        UpdateFirmwareVersion(firmwareVersion);

        LastSeenAt = seenAt;
        LastAvailabilityReportedAt = seenAt;
        Status = DeviceStatus.Online;
    }

    public void MarkOffline(DateTimeOffset reportedAt)
    {
        
        if(LastAvailabilityReportedAt.HasValue && 
            reportedAt < LastAvailabilityReportedAt.Value)
        {
            throw new InvalidOperationException(
                "The last-availability-reported timestamp cannot move backwards.");
        }
            

        LastAvailabilityReportedAt = reportedAt;

        Status = DeviceStatus.Offline;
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