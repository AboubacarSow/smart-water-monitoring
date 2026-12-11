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
                   [AsParameters]GetAllLeakEventsParameters parameters,
                    [FromServices]IMediator mediator,
                    CancellationToken cancellationToken) =>
                    Results.Ok(await mediator.Send(
                        new GetAllLeakEventsQuery(
                            parameters.Status,
                            parameters.DeviceHardwareId,
                            parameters.ZoneHardwareId,
                            parameters.From,
                            parameters.To,
                            parameters.Limit),
                        cancellationToken)))
            .WithName("GetLeakEvents")
            .WithTags("Leak Events")
            .Produces<IReadOnlyList<LeakEventDto>>(StatusCodes.Status200OK);
    
    }
}

public record GetAllLeakEventsParameters(
    [FromQuery(Name = "deviceHardwareId")]string? DeviceHardwareId,
    [FromQuery(Name = "zoneHardwareId")]string? ZoneHardwareId,
    [FromQuery(Name = "from")]DateTimeOffset? From,
    [FromQuery(Name = "to")]DateTimeOffset? To,
    [FromQuery(Name = "limit")]int? Limit,
    [FromQuery(Name = "status")]LeakEventStatus Status = LeakEventStatus.Active);