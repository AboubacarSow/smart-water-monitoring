namespace SmartWater.Domain.Enums;

public enum ValveCommandStatus
{
    Pending = 0,
    Acknowledged = 1,
    Executed = 2,
    Failed = 3,
    Expired = 4
}
