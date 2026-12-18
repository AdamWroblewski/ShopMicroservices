using MassTransit;
using Microsoft.EntityFrameworkCore;
using ShopMicroservices.Catalog.Api.Domain;

namespace ShopMicroservices.Catalog.Api.Persistance;

public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockReservationItem> StockReservationItems => Set<StockReservationItem>();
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
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();

            // Domain idempotency: at most one reservation per OrderId
            entity.HasIndex(x => x.CheckoutId).IsUnique();

            entity.HasMany(x => x.Items)
                .WithOne()
                .HasForeignKey(x => x.StockReservationId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StockReservationItem>(entity =>
        {
            entity.ToTable("StockReservationItems");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ProductId).IsRequired();
            entity.Property(x => x.Quantity).IsRequired();
            entity.HasIndex(x => new { x.StockReservationId, x.ProductId }).IsUnique();
        });

        // Adds MassTransit Inbox, Outbox, and OutboxState tables for idempotent consumers and outbox delivery
        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();

        // Adds MassTransit Inbox, Outbox, and OutboxState tables for idempotent consumers and outbox delivery
        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}