using Carter;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using SmartWater.Application.Valves.Dtos;

namespace SmartWater.Application.Valves.GetByDeviceZone;

public sealed class GetValveByDeviceZoneEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet(
                "/api/devices/{deviceHardwareId}/zones/{zoneHardwareId}/valve",
                async (
                    string deviceHardwareId,
                    string zoneHardwareId,
                    IMediator mediator,
                    CancellationToken cancellationToken) =>
                {
                    var result = await mediator.Send(
                        new GetValveByDeviceZoneQuery(
                            deviceHardwareId,
                            zoneHardwareId),
                        cancellationToken);

                    return result.Status switch
                    {
                        GetValveByDeviceZoneStatus.DeviceNotFound =>
                            Results.NotFound(new
                            {
                                message = "Device with hardware ID " +
                                    deviceHardwareId + " not found."
                            }),
                        GetValveByDeviceZoneStatus.ZoneNotFound =>
                            Results.NotFound(new
                            {
                                message = "Zone with hardware ID " +
                                    zoneHardwareId +
                                    " not found for this device."
                            }),
                        GetValveByDeviceZoneStatus.ValveNotFound =>
                            Results.NotFound(new
                            {
                                message = "No valve is registered for this zone."
                            }),
                        _ => Results.Ok(result.Valve)
                    };
                })
            .WithName("GetValveByDeviceZone")
            .WithTags("Valves")
            .Produces<ValveDto>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);
    }
}
