using Carter;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using SmartWater.Domain.Enums;
using SmartWater.Application.LeakEvents.Dtos;

namespace SmartWater.Application.LeakEvents.GetAll;

public sealed class GetAllLeakEventsEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet(
                "/api/leak-events",
                async (
                    [FromQuery] LeakEventStatus status,
                    [FromQuery] string? deviceHardwareId,
                    [FromQuery] string? zoneHardwareId,
                    [FromQuery(Name = "from")] DateTimeOffset? from,
                    [FromQuery(Name = "to")] DateTimeOffset? to,
                    [FromQuery] int? limit,
                    IMediator mediator,
                    CancellationToken cancellationToken) =>
                    Results.Ok(await mediator.Send(
                        new GetAllLeakEventsQuery(
                            status,
                            deviceHardwareId,
                            zoneHardwareId,
                            from,
                            to,
                            limit),
                        cancellationToken)))
            .WithName("GetLeakEvents")
            .WithTags("Leak Events")
            .Produces<IReadOnlyList<LeakEventDto>>(StatusCodes.Status200OK);
    }
}
