using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderService.Domain.Common;
using OrderService.Domain.Products;

namespace OrderService.Infrastructure.Persistence.Configurations;

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products", table =>
            table.HasCheckConstraint("ck_products_available_quantity", "available_quantity >= 0"));

        builder.HasKey(product => product.Id);
        builder.Property(product => product.Id).ValueGeneratedNever();

        // Read-only properties are only mapped when configured explicitly; EF writes their backing fields.
        builder.Property(product => product.Name);
        builder.Property(product => product.AvailableQuantity);

        builder.ComplexProperty(product => product.UnitPrice, money =>
        {
            money.Property(m => m.Amount)
                .HasColumnName("unit_price")
                .HasPrecision(18, 2);

            money.Property(m => m.Currency)
                .HasColumnName("currency")
                .HasColumnType("char(3)")
                .HasConversion(currency => currency.Code, code => Currency.From(code));
        });
    }
}
