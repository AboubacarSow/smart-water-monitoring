using Carter;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace SmartWater.Application.Telemetry.SearchBy;

public sealed class GetZoneTelemetryEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet(
                "/api/devices/{deviceHardwareId}/zones/{zoneHardwareId}/telemetry",
                async (
                    string deviceHardwareId,
                    string zoneHardwareId,
                    [FromQuery(Name = "from")] DateTimeOffset? from,
                    [FromQuery(Name = "to")] DateTimeOffset? to,
                    [FromQuery] int? limit,
                    IMediator mediator,
                    CancellationToken cancellationToken) =>
                {
                    var result = await mediator.Send(
                        new GetZoneTelemetryQuery(
                            deviceHardwareId,
                            zoneHardwareId,
                            from,
                            to,
                            limit),
                        cancellationToken);

                    return result.Status switch
                    {
                        GetTelemetryStatus.DeviceNotFound =>
                            Results.NotFound(new { message = "Device with hardware ID " + deviceHardwareId + " not found." }),
                        GetTelemetryStatus.ZoneNotFound =>
                            Results.NotFound(new
                            {
                                message = "Zone with hardware ID " + zoneHardwareId + " not found for this device."
                            }),
                        _ => Results.Ok(result.Measurements)
                    };
                })
            .WithName("GetZoneTelemetry")
            .WithTags("Telemetry")
            .Produces<IReadOnlyList<GetZoneTelemetryResult>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status400BadRequest);
    }
}
