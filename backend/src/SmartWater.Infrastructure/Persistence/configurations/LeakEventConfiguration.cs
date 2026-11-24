using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartWater.Domain.Entities;

namespace SmartWater.Infrastructure.Persistence.Configurations;

public class LeakEventConfiguration : IEntityTypeConfiguration<LeakEvent>
{
    public void Configure(EntityTypeBuilder<LeakEvent> builder)
    {
        builder.ToTable("LeakEvents");

        builder.HasKey(x => x.Id);

        builder.HasOne<Device>()
            .WithMany()
            .HasForeignKey(x => x.DeviceId)
            .OnDelete(DeleteBehavior.Restrict);
        
        builder.Property(x => x.DetectionSource)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.HasOne<Zone>()
            .WithMany()
            .HasForeignKey(x => x.ZoneId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
