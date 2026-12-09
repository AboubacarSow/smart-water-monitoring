using SmartWater.Application.Devices.Dtos;
using SmartWater.Application.LeakEvents.Dtos;

namespace SmartWater.Application.Dashboard.Dtos;

public sealed record DashboardDto(
    IReadOnlyList<DashboardDeviceDto> Devices,
    IReadOnlyList<LeakEventDto> LeakEvents);
