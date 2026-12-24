using SmartWater.Application.Telemetry.Dtos;
using SmartWater.Domain.Enums;
using SmartWater.Domain.Models;

namespace SmartWater.Application.Devices.Dtos;

public sealed record DeviceListItemDto(
    Guid Id,
    string HardwareId,
    string Name,
    string? FirmwareVersion,
    DeviceStatus Status,
    DateTimeOffset? LastSeenAt,
    int ZoneCount);

public sealed record ValveReportedStateDto(
    ValveState ReportedState,
    DateTimeOffset? LastReportedAt,
    ZoneSafety? Safety = null);

public sealed record DeviceZoneDto(
    string HardwareId,
    string Name,
    bool IsEnabled,
    ValveReportedStateDto? Valve,
    TelemetryDto? LatestMeasurement);
public sealed record DeviceZoneWithAllTelemetryDto(
    string HardwareId,
    string Name,
    bool IsEnabled,
    ValveReportedStateDto? Valve,
    TelemetryDto? LatestMeasurement,
    IReadOnlyList<TelemetryDto> Measurements);

public sealed record DashboardDeviceDto(
    string HardwareId,
    string Name,
    string? FirmwareVersion,
    DeviceStatus Status,
    DateTimeOffset? LastSeenAt,
    IReadOnlyList<DeviceZoneWithAllTelemetryDto> Zones);

public sealed record DeviceDto(
    Guid Id,
    string HardwareId,
    string Name,
    string? FirmwareVersion,
    DeviceStatus Status,
    DateTimeOffset? LastSeenAt,
    DateTimeOffset? LastAvailabilityReportedAt,
    IReadOnlyList<DeviceZoneDto> Zones);
