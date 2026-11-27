using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using SmartWater.Application.Models;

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

    DatabaseFacade Database {get;}

    DbSet<OutboxMessage> OutboxMessages { get; }    
    Task<int> SaveChangesAsync(
        CancellationToken cancellationToken = default);
}