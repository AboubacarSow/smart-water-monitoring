using Carter;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using SmartWater.Application.Valves.Dtos;

namespace SmartWater.Application.Valves.GetByDevice;

public sealed class GetValvesByDeviceEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet(
                "/api/devices/{deviceHardwareId}/valves",
                async (
                    [FromRoute] string deviceHardwareId,
                    [FromQuery] int? limit,
                    IMediator mediator,
                    CancellationToken cancellationToken) =>
                {
                    var result = await mediator.Send(
                        new GetValvesByDeviceQuery(
                            deviceHardwareId,
                            limit),
                        cancellationToken);

                    return result.Status switch
                    {
                        GetValvesByDeviceStatus.DeviceNotFound =>
                            Results.NotFound(new
                            {
                                message = "Device with hardware ID " +
                                    deviceHardwareId + " not found."
                            }),
                        _ => Results.Ok(result.Valves)
                    };
                })
            .WithName("GetValvesByDevice")
            .WithTags("Valves")
            .Produces<IReadOnlyList<ValveDto>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);
    }
}
