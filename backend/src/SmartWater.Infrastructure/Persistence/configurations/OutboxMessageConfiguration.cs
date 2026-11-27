using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartWater.Application.Models;

namespace SmartWater.Infrastructure.Persistence.Configurations;

public sealed class OutboxMessageConfiguration
    : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("OutboxMessages");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Type)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.Topic)
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(x => x.Payload)
            .IsRequired();

        builder.Property(x => x.QualityOfService)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.PublishedAt);

        builder.Property(x => x.Attempts)
            .IsRequired();

        builder.Property(x => x.LastError)
            .HasMaxLength(2000);

        
        builder.Property(x => x.Status)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.LockId);

        builder.Property(x => x.LockedUntil);

        builder.HasIndex(x => new
        {
            x.Status,
            x.LockedUntil,
            x.CreatedAt
        });

        builder.HasIndex(x => new
        {
            x.PublishedAt,
            x.CreatedAt
        });
    }
}