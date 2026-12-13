using Carter;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using SmartWater.Application.ValveCommands.Dtos;

namespace SmartWater.Application.ValveCommands.GetAllByDeviceZone;

public sealed class GetAllByDeviceZoneEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet(
                "/api/devices/{deviceHardwareId}/zones/{zoneHardwareId}/valve-commands",
                async (
                    [FromRoute]string deviceHardwareId,
                    [FromRoute]string zoneHardwareId,
                    [FromQuery] int? limit,
                    IMediator mediator,
                    CancellationToken cancellationToken) =>
                    Results.Ok(await mediator.Send(
                        new GetAllByDeviceZoneQuery(
                            deviceHardwareId,
                            zoneHardwareId,
                            limit),
                        cancellationToken)))
            .WithName("GetValveCommandsByDeviceZone")
            .WithTags("Valve Commands")
            .Produces<IReadOnlyList<ValveCommandDto>>(StatusCodes.Status200OK);
    }
}