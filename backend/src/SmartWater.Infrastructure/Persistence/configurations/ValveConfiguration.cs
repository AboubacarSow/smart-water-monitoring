using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartWater.Domain.Entities;

namespace SmartWater.Infrastructure.Persistence.Configurations;

public class ValveConfiguration : IEntityTypeConfiguration<Valve>
{
    public void Configure(EntityTypeBuilder<Valve> builder)
    {
        builder.ToTable("Valves");

        builder.HasKey(x => x.Id);

        builder.HasIndex(x => x.ZoneId)
            .IsUnique();

        builder.Property(x => x.ReportedState)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.HasOne<Zone>()
            .WithMany()
            .HasForeignKey(x => x.ZoneId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
