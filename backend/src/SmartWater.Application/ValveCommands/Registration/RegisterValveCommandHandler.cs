using System.Text.Json;
using SmartWater.Application.Messaging.Contracts;
using SmartWater.Application.Models;
using SmartWater.Domain.Enums;

namespace SmartWater.Application.ValveCommands.Registration;

public sealed record RegisterValveCommandCommand(
    string DeviceHardwareId,
    string ZoneHardwareId,
    ValveState TargetState,
    DateTimeOffset ExpiresAt,
    ValveCommandType Type = ValveCommandType.SetState
) : IRequest<RegisterValveCommandResult>;

public enum RegisterValveCommandStatus
{
    Registered = 0,
    DeviceNotFound = 1,
    ZoneNotFound = 2,
    ValveNotFound = 3,
    ZoneDisabled = 4,
    InvalidExpiration = 5
}

public sealed record RegisterValveCommandResult(
    RegisterValveCommandStatus Status,
    Guid? CommandId = null
);

public sealed class RegisterValveCommandValidator
    : AbstractValidator<RegisterValveCommandCommand>
{
    public RegisterValveCommandValidator()
    {
        RuleFor(x => x.DeviceHardwareId)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.ZoneHardwareId)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.TargetState)
            .Must(state =>
                state is ValveState.Open or ValveState.Closed)
            .WithMessage("Target state must be Open or Closed.");

        RuleFor(x => x.ExpiresAt)
            .NotEmpty();
    }
}

public sealed class RegisterValveCommandHandler
    : IRequestHandler<RegisterValveCommandCommand, RegisterValveCommandResult>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly TimeProvider _timeProvider;

    public RegisterValveCommandHandler(
        IApplicationDbContext dbContext,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _timeProvider = timeProvider;
    }

    public async ValueTask<RegisterValveCommandResult> Handle(
        RegisterValveCommandCommand request,
        CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();

        if (request.ExpiresAt <= now)
        {
           return new RegisterValveCommandResult(RegisterValveCommandStatus.InvalidExpiration);
        }

        var device = await _dbContext.Devices
            .FirstOrDefaultAsync(
                x => x.HardwareId == request.DeviceHardwareId,
                cancellationToken);

        if (device is null)
        {
            return new RegisterValveCommandResult(
                RegisterValveCommandStatus.DeviceNotFound);
        }

        var zone = await _dbContext.Zones
            .FirstOrDefaultAsync(
                x => x.DeviceId == device.Id &&
                     x.HardwareZoneId == request.ZoneHardwareId,
                cancellationToken);

        if (zone is null)
        {
            return new RegisterValveCommandResult(
                RegisterValveCommandStatus.ZoneNotFound);
        }

        if (!zone.IsEnabled)
        {
            return new RegisterValveCommandResult(
                RegisterValveCommandStatus.ZoneDisabled);
        }

        var valve = await _dbContext.Valves
            .FirstOrDefaultAsync(
                x => x.ZoneId == zone.Id,
                cancellationToken);

        if (valve is null)
        {
            return new RegisterValveCommandResult(
                RegisterValveCommandStatus.ValveNotFound);
        }

        var valveCommand = ValveCommand.Create(
            valve.Id,
            request.TargetState,
            now,
            request.ExpiresAt,
            request.Type);

        var message = new ValveCommandMessage(
        // Version 2 makes firmware without these commands ignore them,
        // instead of treating them as a plain close.
        SchemaVersion: request.Type == ValveCommandType.SetState ? 1 : 2,
        CommandId: valveCommand.Id,
        DeviceId: device.HardwareId,
        IssuedAt: valveCommand.CreatedAt,
        ExpiresAt: valveCommand.ExpiresAt,
        ZoneId: zone.HardwareZoneId,
        TargetState: valveCommand.TargetState.ToString(),
        CommandType: valveCommand.Type.ToString());

        var payload = JsonSerializer.Serialize(message);

        var outboxMessage = OutboxMessage.Create(
            type: "ValveCommand",
            topic: $"smartwater/v1/devices/{device.HardwareId}/commands",
            payload: payload,
            qualityOfService: 1,
            createdAt: now);

        _dbContext.ValveCommands.Add(valveCommand);
        _dbContext.OutboxMessages.Add(outboxMessage);

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new RegisterValveCommandResult(
            RegisterValveCommandStatus.Registered,
            valveCommand.Id);
    }
}

