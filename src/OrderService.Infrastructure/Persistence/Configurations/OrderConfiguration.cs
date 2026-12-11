using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderService.Domain.Orders;
using OrderService.Domain.Products;

namespace OrderService.Infrastructure.Persistence.Configurations;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders", table =>
            table.HasCheckConstraint("ck_orders_status", "status IN ('Draft', 'Placed', 'Confirmed', 'Canceled')"));

        builder.HasKey(order => order.Id);
        builder.Property(order => order.Id).ValueGeneratedNever();
        builder.Property(order => order.CustomerId);
        builder.Property(order => order.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(order => order.CreatedAt);

        // The currency column belongs to the total; Currency only reads it.
        builder.Ignore(order => order.Currency);
        builder.ComplexProperty(order => order.Total, money =>
        {
            money.Property(m => m.Amount)
                .HasColumnName("total")
                .HasPrecision(18, 2);

            money.Property(m => m.Currency)
                .HasColumnName("currency")
                .HasColumnType("char(3)")
                .HasConversion<CurrencyConverter>();
        });

        // Owned: items live and die with the order and are always loaded with it.
        builder.OwnsMany(order => order.Items, item =>
        {
            item.ToTable("order_items", table =>
                table.HasCheckConstraint("ck_order_items_quantity", "quantity > 0"));

            item.WithOwner().HasForeignKey("OrderId");
            item.HasKey("OrderId", nameof(OrderItem.ProductId));

            item.Property(i => i.ProductId);
            item.Property(i => i.UnitPrice).HasPrecision(18, 2);
            item.Property(i => i.Quantity);
            item.Ignore(i => i.LineTotal);

            // A product with orders cannot be deleted; the order keeps its own copy of the price.
            item.HasOne<Product>().WithMany().HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Restrict);
        });

        // The listing orders by created_at DESC, id DESC, with or without the customer filter.
        builder.HasIndex(order => new { order.CustomerId, order.CreatedAt, order.Id }).IsDescending(false, true, true);
        builder.HasIndex(order => new { order.CreatedAt, order.Id }).IsDescending(true, true);
    }
}
