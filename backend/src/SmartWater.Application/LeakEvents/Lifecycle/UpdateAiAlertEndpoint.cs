using Carter;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using SmartWater.Application.LeakEvents.Dtos;

namespace SmartWater.Application.LeakEvents.Lifecycle;

public sealed class UpdateAiAlertEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        Map(app, "acknowledge", AiAlertAction.Acknowledge);
        Map(app, "resolve", AiAlertAction.Resolve);
    }

    private static void Map(
        IEndpointRouteBuilder app,
        string path,
        AiAlertAction action) =>
        app.MapPost(
                $"/api/leak-events/{{id:guid}}/{path}",
                async (
                    Guid id,
                    [FromServices] IMediator mediator,
                    CancellationToken cancellationToken) =>
                {
                    var result = await mediator.Send(
                        new UpdateAiAlertCommand(id, action),
                        cancellationToken);

                    return result.Status switch
                    {
                        UpdateAiAlertStatus.Updated =>
                            Results.Ok(result.LeakEvent),
                        UpdateAiAlertStatus.NotFound =>
                            Results.NotFound(new
                            {
                                message = "Leak event not found."
                            }),
                        UpdateAiAlertStatus.NotAiAlert =>
                            Results.Conflict(new
                            {
                                message = "Only AI alerts can be updated manually; the sensor clears physical leaks."
                            }),
                        _ => Results.Conflict(new
                        {
                            message = "The alert has already been handled."
                        })
                    };
                })
            .WithName($"{action}AiAlert")
            .WithTags("Leak Events")
            .Produces<LeakEventDto>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);
}
