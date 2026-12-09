using Carter;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using SmartWater.Application.Dashboard.Dtos;

namespace SmartWater.Application.Dashboard.Get;

public sealed class GetDashboardEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet(
                "/api/dashboard",
                async (IMediator mediator, CancellationToken cancellationToken) =>
                    Results.Ok(await mediator.Send(
                        new GetDashboardQuery(),
                        cancellationToken)))
            .WithName("GetDashboard")
            .WithTags("Dashboard")
            .Produces<DashboardDto>(StatusCodes.Status200OK);
    }
}