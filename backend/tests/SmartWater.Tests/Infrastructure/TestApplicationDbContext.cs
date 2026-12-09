using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SmartWater.Application.Abstractions.Persistence;
using SmartWater.Application.Models;
using SmartWater.Domain.Entities;
using SmartWater.Domain.Models;

namespace SmartWater.Tests.Infrastructure;

public sealed class TestApplicationDbContext 
: DbContext, IApplicationDbContext
{
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<Zone> Zones => Set<Zone>();
    public DbSet<Valve> Valves => Set<Valve>();
    public DbSet<LeakEvent> LeakEvents => Set<LeakEvent>();
    public DbSet<ValveCommand> ValveCommands => Set<ValveCommand>();

    public DbSet<FlowMeasurement> FlowMeasurements => Set<FlowMeasurement>();

    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public TestApplicationDbContext(
        DbContextOptions<TestApplicationDbContext> options)
        : base(options)
    {
    }

    protected override void ConfigureConventions(
        ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTimeOffset>()
            .HaveConversion<DateTimeOffsetTicksConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Device>()
            .HasIndex(x => x.HardwareId)
            .IsUnique();

        modelBuilder.Entity<Zone>()
            .HasIndex(x => new
            {
                x.DeviceId,
                x.HardwareZoneId
            })
            .IsUnique();

        modelBuilder.Entity<Valve>()
            .HasIndex(x => x.ZoneId)
            .IsUnique();

        modelBuilder.Entity<Zone>()
            .HasOne<Device>()
            .WithMany()
            .HasForeignKey(x => x.DeviceId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Valve>()
            .HasOne<Zone>()
            .WithMany()
            .HasForeignKey(x => x.ZoneId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<LeakEvent>()
            .HasOne<Device>()
            .WithMany()
            .HasForeignKey(x => x.DeviceId);

        modelBuilder.Entity<LeakEvent>()
            .HasOne<Zone>()
            .WithMany()
            .HasForeignKey(x => x.ZoneId);

        modelBuilder.Entity<ValveCommand>()
            .HasOne<Valve>()
            .WithMany()
            .HasForeignKey(x => x.ValveId);

        modelBuilder.Entity<FlowMeasurement>(entity =>
        {
            entity.HasKey(x => x.MessageId);

            entity.Property(x => x.FlowRateLitersPerMinute)
                .IsRequired();

            entity.Property(x => x.TotalVolumeLiters)
                .IsRequired();

            entity.Property(x => x.MeasuredAt)
                .IsRequired();

            entity.HasOne<Device>()
                .WithMany()
                .HasForeignKey(x => x.DeviceId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<Zone>()
                .WithMany()
                .HasForeignKey(x => x.ZoneId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => new
            {
                x.DeviceId,
                x.ZoneId,
                x.MeasuredAt
            });
        });
    
       
        modelBuilder.Entity<ProcessedMessage>(entity =>
        {
            entity.HasKey(x => x.MessageId);

            entity.Property(x => x.DeviceId)
                .IsRequired();


            entity.Property(x => x.MessageType)
                .IsRequired();

            entity.Property(x => x.ProcessedAt)
                .IsRequired();

            entity.HasOne<Device>()
                .WithMany()
                .HasForeignKey(x => x.DeviceId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<Zone>()
                .WithMany()
                .HasForeignKey(x => x.ZoneId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}

public sealed class DateTimeOffsetTicksConverter
    : ValueConverter<DateTimeOffset, long>
{
    public DateTimeOffsetTicksConverter()
        : base(
            value => value.UtcTicks,
            ticks => new DateTimeOffset(ticks, TimeSpan.Zero))
    {
    }
}
