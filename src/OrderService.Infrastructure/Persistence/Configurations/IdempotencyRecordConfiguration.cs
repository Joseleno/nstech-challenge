using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderService.Application.Abstractions;

namespace OrderService.Infrastructure.Persistence.Configurations;

internal sealed class IdempotencyRecordConfiguration : IEntityTypeConfiguration<IdempotencyRecord>
{
    public void Configure(EntityTypeBuilder<IdempotencyRecord> builder)
    {
        // No foreign key to orders: the key is inserted first, and the order only when the transaction saves.
        builder.ToTable("idempotency_keys");

        builder.HasKey(record => new { record.PrincipalId, record.Key });

        builder.Property(record => record.PrincipalId).HasColumnType("text");
        builder.Property(record => record.Key).HasColumnName("idempotency_key").HasMaxLength(64);
    }
}
