using ConduitR.Abstractions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using SmartWater.Application.Abstractions.Persistence;
using SmartWater.Domain.Entities;

namespace SmartWater.Application.Devices.Registration;

public sealed record RegisteredZoneResult(
    Guid Id,
    string HardwareZoneId,
    string Name);

public sealed record RegisterDeviceResult(
    Guid Id,
    string HardwareId,
    string Name,
    IReadOnlyCollection<RegisteredZoneResult> Zones);



public sealed record RegisterZoneCommand(
    string HardwareZoneId,
    string Name);

public sealed record RegisterDeviceCommand(
    string HardwareId,
    string Name,
    string? FirmwareVersion,
    IReadOnlyCollection<RegisterZoneCommand> Zones)
    : IRequest<RegisterDeviceResult>;


public sealed class RegisterDeviceCommandValidator
    : AbstractValidator<RegisterDeviceCommand>
{
    public RegisterDeviceCommandValidator()
    {
        RuleFor(x => x.HardwareId)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(150);

        RuleFor(x => x.FirmwareVersion)
            .MaximumLength(50);

        RuleFor(x => x.Zones)
            .NotNull();

        RuleForEach(x => x.Zones)
            .ChildRules(zone =>
            {
                zone.RuleFor(x => x.HardwareZoneId)
                    .NotEmpty()
                    .MaximumLength(100);

                zone.RuleFor(x => x.Name)
                    .NotEmpty()
                    .MaximumLength(150);
            });

        RuleFor(x => x.Zones)
            .Must(HaveUniqueHardwareIds)
            .WithMessage(
                "Zone hardware identifiers must be unique.");
    }

    private static bool HaveUniqueHardwareIds(
        IReadOnlyCollection<RegisterZoneCommand>? zones)
    {
        if (zones is null)
            return false;

        var identifiers = zones
            .Select(z => z.HardwareZoneId?.Trim())
            .ToList();

        return identifiers.Count ==
               identifiers.Distinct(StringComparer.Ordinal).Count();
    }
}

public sealed class RegisterDeviceCommandHandler 
: IRequestHandler<RegisterDeviceCommand, RegisterDeviceResult>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly TimeProvider _timeProvider;

    public RegisterDeviceCommandHandler(
        IApplicationDbContext dbContext,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _timeProvider = timeProvider;
    }

    public async ValueTask<RegisterDeviceResult> Handle(
        RegisterDeviceCommand command,
        CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetUtcNow();
        var hardwareId = command.HardwareId.Trim();

        var device = await _dbContext.Devices
            .SingleOrDefaultAsync(
                d => d.HardwareId == hardwareId,
                cancellationToken);

        if (device is null)
        {
            device = Device.Register(
                hardwareId,
                command.Name,
                now);

            _dbContext.Devices.Add(device);
        }
        else
        {
            device.UpdateName(command.Name);
        }

        device.MarkSeen(now, command.FirmwareVersion);

        var existingZones = await _dbContext.Zones
            .Where(z => z.DeviceId == device.Id)
            .ToListAsync(cancellationToken);

        var registeredZones =
            new List<RegisteredZoneResult>();

        foreach (var zoneCommand in command.Zones)
        {
            var hardwareZoneId =
                zoneCommand.HardwareZoneId.Trim();

            var zone = existingZones.SingleOrDefault(
                z => z.HardwareZoneId == hardwareZoneId);

            if (zone is null)
            {
                zone = Zone.Register(
                    device.Id,
                    hardwareZoneId,
                    zoneCommand.Name,
                    now);

                _dbContext.Zones.Add(zone);

                var valve = Valve.Register(zone.Id, now);

                _dbContext.Valves.Add(valve);
            }
            else
            {
                zone.UpdateName(zoneCommand.Name);
                zone.Enable();
            }

            registeredZones.Add(
                new RegisteredZoneResult(
                    zone.Id,
                    zone.HardwareZoneId,
                    zone.Name));
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new RegisterDeviceResult(
            device.Id,
            device.HardwareId,
            device.Name,
            registeredZones);
    }
}