using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartWater.Domain.Entities;

namespace SmartWater.Infrastructure.Persistence.Configurations;

public class ValveCommandConfiguration : IEntityTypeConfiguration<ValveCommand>
{
    public void Configure(EntityTypeBuilder<ValveCommand> builder)
    {
        builder.ToTable("ValveCommands");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.Type)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(SmartWater.Domain.Enums.ValveCommandType.SetState)
            .IsRequired();

        builder.HasOne<Valve>()
            .WithMany()
            .HasForeignKey(x => x.ValveId);
        
    }
}