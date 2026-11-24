using Microsoft.EntityFrameworkCore;
using SmartWater.Application.LeakEvents.Recording;
using SmartWater.Application.Models;
using SmartWater.Domain.Entities;
using SmartWater.Domain.Models;

namespace SmartWater.Application.Abstractions.Persistence;

public interface IApplicationDbContext
{
    DbSet<Device> Devices { get; }

    DbSet<Zone> Zones { get; }

    DbSet<Valve> Valves { get; }

    DbSet<LeakEvent> LeakEvents { get; }

    DbSet<ValveCommand> ValveCommands { get; }

    DbSet<FlowMeasurement> FlowMeasurements { get; }


    DbSet<ProcessedMessage> ProcessedMessages { get; }

    Task<int> SaveChangesAsync(
        CancellationToken cancellationToken = default);
}