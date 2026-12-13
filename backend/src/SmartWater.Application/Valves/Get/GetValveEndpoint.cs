using Carter;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using SmartWater.Application.Valves.Dtos;

namespace SmartWater.Application.Valves.Get;

public sealed class GetValveEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet(
                "/api/valves/{valveId:guid}",
                async (
                    Guid valveId,
                    IMediator mediator,
                    CancellationToken cancellationToken) =>
                {
                    var result = await mediator.Send(
                        new GetValveQuery(valveId),
                        cancellationToken);

                    return result.Status == GetValveStatus.NotFound
                        ? Results.NotFound(new { message = "Valve not found." })
                        : Results.Ok(result.Valve);
                })
            .WithName("GetValve")
            .WithTags("Valves")
            .Produces<ValveDto>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);
    }
}
