using Carter;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using SmartWater.Application.Devices.Dtos;

namespace SmartWater.Application.Devices.GetAll;

public sealed class GetAllDevicesEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet(
                "/api/devices",
                async (IMediator mediator, CancellationToken cancellationToken) =>
                    Results.Ok(await mediator.Send(
                        new GetAllDevicesQuery(),
                        cancellationToken)))
            .WithName("GetDevices")
            .WithTags("Devices")
            .Produces<IReadOnlyList<DeviceListItemDto>>(StatusCodes.Status200OK);
    }
}