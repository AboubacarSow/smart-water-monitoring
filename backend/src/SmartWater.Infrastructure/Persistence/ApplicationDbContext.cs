using Microsoft.EntityFrameworkCore;
using SmartWater.Application.Abstractions.Persistence;
using SmartWater.Application.LeakEvents.Recording;
using SmartWater.Application.Models;
using SmartWater.Domain.Entities;
using SmartWater.Domain.Models;

namespace SmartWater.Infrastructure.Persistence;

public sealed class ApplicationDbContext : DbContext, IApplicationDbContext
{
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<Zone> Zones => Set<Zone>();
    public DbSet<Valve> Valves => Set<Valve>();
    public DbSet<LeakEvent> LeakEvents => Set<LeakEvent>();
    public DbSet<ValveCommand> ValveCommands => Set<ValveCommand>();
    public DbSet<FlowMeasurement> FlowMeasurements => Set<FlowMeasurement>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();
    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

       modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }

   
}