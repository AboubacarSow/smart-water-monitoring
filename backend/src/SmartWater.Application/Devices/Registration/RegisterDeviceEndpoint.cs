using Carter;
using ConduitR.Abstractions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using SmartWater.Application.Devices.Registration;

namespace SmartWater.Api.Devices.Registration;

public sealed class RegisterDeviceEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost(
            "/api/devices/register",
            async (
                RegisterDeviceCommand command,
                IMediator mediator,
                CancellationToken cancellationToken) =>
            {
                var result = await mediator.Send(
                    command,
                    cancellationToken);

                return Results.Ok(result);
            }).WithName("RegisterDevice")
            .WithTags("Devices")
            .Produces<RegisterDeviceResult>(StatusCodes.Status200OK);
    }
}