using Carter;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using SmartWater.Application.ValveCommands.Dtos;

namespace SmartWater.Application.ValveCommands.GetAllByDevice;

public sealed class GetAllByDeviceEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet(
                "/api/devices/{deviceHardwareId}/valve-commands",
                async (
                    [FromRoute]string deviceHardwareId,
                    [FromQuery] int? limit,
                    IMediator mediator,
                    CancellationToken cancellationToken) =>
                    Results.Ok(await mediator.Send(
                        new GetAllByDeviceQuery(deviceHardwareId, limit),
                        cancellationToken)))
            .WithName("GetValveCommandsByDevice")
            .WithTags("Valve Commands")
            .Produces<IReadOnlyList<ValveCommandDto>>(StatusCodes.Status200OK);
    }
}