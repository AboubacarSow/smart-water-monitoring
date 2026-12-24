using Carter;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using SmartWater.Domain.Enums;

namespace SmartWater.Application.ValveCommands.Registration;


public sealed record RegisterValveCommandRequest(
    ValveState TargetState,
    DateTimeOffset ExpiresAt
);
public sealed class RegisterValveEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost(
            "/api/devices/{deviceHardwareId}/zones/{zoneHardwareId}/valve-commands",
            async (
                string deviceHardwareId,
                string zoneHardwareId,
                [FromBody] RegisterValveCommandRequest request,
                IMediator mediator,
                CancellationToken cancellationToken) =>
            {
                var command = new RegisterValveCommandCommand(
                    deviceHardwareId,
                    zoneHardwareId,
                    request.TargetState,
                    request.ExpiresAt);

                var result = await mediator.Send(
                    command,
                    cancellationToken);

                return ToHttpResult(result);
            })
            .WithName("CreateValveCommand")
            .WithTags("Valve Commands")
            .Produces<RegisterValveCommandResult>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);

        MapSafetyCommand(app, "lockout-reset", ValveCommandType.ResetLockout);
        MapSafetyCommand(
            app, "actuator-recovery", ValveCommandType.RecoverActuator);
    }

    private static void MapSafetyCommand(
        IEndpointRouteBuilder app,
        string path,
        ValveCommandType type) =>
        app.MapPost(
            $"/api/devices/{{deviceHardwareId}}/zones/{{zoneHardwareId}}/{path}",
            async (
                string deviceHardwareId,
                string zoneHardwareId,
                IMediator mediator,
                TimeProvider timeProvider,
                CancellationToken cancellationToken) =>
                // Neither command ever opens the valve.
                ToHttpResult(await mediator.Send(
                    new RegisterValveCommandCommand(
                        deviceHardwareId,
                        zoneHardwareId,
                        ValveState.Closed,
                        timeProvider.GetUtcNow().AddMinutes(1),
                        type),
                    cancellationToken)))
            .WithName($"Create{type}Command")
            .WithTags("Valve Commands")
            .Produces<RegisterValveCommandResult>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);

    private static IResult ToHttpResult(RegisterValveCommandResult result) =>
                result.Status switch
                {
                    RegisterValveCommandStatus.Registered =>
                        Results.Created(
                            $"/api/valve-commands/{result.CommandId}",
                            result),
                    
                    RegisterValveCommandStatus.InvalidExpiration =>
                        Results.BadRequest(new
                        {
                            message = "Expiration time must be in the future."
                        }),

                    RegisterValveCommandStatus.DeviceNotFound =>
                        Results.NotFound(new
                        {
                            message = "Device not found."
                        }),

                    RegisterValveCommandStatus.ZoneNotFound =>
                        Results.NotFound(new
                        {
                            message = "Zone not found for this device."
                        }),

                    RegisterValveCommandStatus.ValveNotFound =>
                        Results.NotFound(new
                        {
                            message = "No valve is registered for this zone."
                        }),

                    RegisterValveCommandStatus.ZoneDisabled =>
                        Results.Conflict(new
                        {
                            message = "Cannot create a command for a disabled zone."
                        }),

                    _ => Results.BadRequest()
                };
}
