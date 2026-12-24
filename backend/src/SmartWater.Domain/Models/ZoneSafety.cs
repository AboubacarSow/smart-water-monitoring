namespace SmartWater.Domain.Models;

/// <summary>Safety details reported by the device with its valve state.</summary>
public sealed record ZoneSafety(
    string ZoneState,
    string LeakStatus,
    string ActuatorStatus,
    bool RecoveryPending);
