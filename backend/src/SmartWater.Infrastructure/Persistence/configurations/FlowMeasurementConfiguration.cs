using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartWater.Domain.Entities;
using SmartWater.Domain.Models;

namespace SmartWater.Infrastructure.Persistence.Configurations;

public class FlowMeasurementConfiguration : IEntityTypeConfiguration<FlowMeasurement>
{
    public void Configure(EntityTypeBuilder<FlowMeasurement> builder)
    {
        builder.ToTable("FlowMeasurements");

        builder.HasKey(x => x.MessageId);

        builder.Property(x => x.FlowRateLitersPerMinute)
            .IsRequired();

        builder.Property(x => x.MeasuredAt)
            .IsRequired();

        builder.HasOne<Device>()
            .WithMany()
            .HasForeignKey(x => x.DeviceId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Zone>()
            .WithMany()
            .HasForeignKey(x => x.ZoneId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}