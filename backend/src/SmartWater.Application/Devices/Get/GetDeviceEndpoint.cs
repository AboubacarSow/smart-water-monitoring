using Carter;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace SmartWater.Application.Devices.Get;

public sealed class GetDeviceEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet(
                "/api/devices/{deviceHardwareId}",
                async (
                    string deviceHardwareId,
                    IMediator mediator,
                    CancellationToken cancellationToken) =>
                {
                    var result = await mediator.Send(
                        new GetDeviceQuery(deviceHardwareId),
                        cancellationToken);

                    return result.Status == GetDeviceStatus.NotFound
                        ? Results.NotFound(new { message = "Device with hardware ID " + deviceHardwareId + " not found." })
                        : Results.Ok(result.Device);
                })
            .WithName("GetDevice")
            .WithTags("Devices")
            .Produces<GetDeviceResult>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);
    }
}
