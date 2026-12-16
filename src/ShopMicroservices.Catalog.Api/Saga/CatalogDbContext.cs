using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace ShopMicroservices.Catalog.Api.Saga;

public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();

    public DbSet<StockReservation> StockReservations => Set<StockReservation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Product>(entity =>
        {
            entity.ToTable("Products");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Price).HasPrecision(18, 2);
            entity.Property(x => x.StockQuantity).IsRequired();
        });

        modelBuilder.Entity<StockReservation>(entity =>
        {
            entity.ToTable("StockReservations");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.CheckoutId).IsRequired();
            entity.Property(x => x.CreatedAtUtc).IsRequired();

            // Domain idempotency: at most one reservation per OrderId
            entity.HasIndex(x => x.CheckoutId).IsUnique();
        });

        // Adds MassTransit Inbox, Outbox, and OutboxState tables for idempotent consumers and outbox delivery
        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}

public sealed class Product
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public decimal Price { get; set; }

    public int StockQuantity { get; set; }
}

public sealed class StockReservation
{
    public Guid Id { get; set; }

    public Guid CheckoutId { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}