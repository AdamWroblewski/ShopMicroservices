using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using ShopMicroservices.Contracts;
using System.Text.Json;

namespace ShopMicroservices.Ordering.Api.Persistence;

public class OrderingDbContext(DbContextOptions<OrderingDbContext> options) : DbContext(options)
{
    public DbSet<OrderCheckoutState> OrderCheckoutStates => Set<OrderCheckoutState>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var itemsConverter = new ValueConverter<List<BasketItemContract>, string>(
            v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
            v => JsonSerializer.Deserialize<List<BasketItemContract>>(v, (JsonSerializerOptions?)null) ?? new());

        var itemsComparer = new ValueComparer<List<BasketItemContract>>(
            (c1, c2) => JsonSerializer.Serialize(c1, (JsonSerializerOptions?)null) == JsonSerializer.Serialize(c2, (JsonSerializerOptions?)null),
            c => JsonSerializer.Serialize(c, (JsonSerializerOptions?)null).GetHashCode(),
            c => JsonSerializer.Deserialize<List<BasketItemContract>>(JsonSerializer.Serialize(c, (JsonSerializerOptions?)null), (JsonSerializerOptions?)null) ?? new());
        
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<OrderCheckoutState>(entity =>
        {
            entity.ToTable("OrderCheckoutStates");
            entity.HasKey(x => x.CorrelationId);
            entity.Property(x => x.CorrelationId).ValueGeneratedNever();
            entity.Property(x => x.CurrentState).HasMaxLength(64).IsRequired();
            entity.Property(x => x.CustomerId).HasMaxLength(128).IsRequired();
            entity.Property(x => x.TotalAmount).HasPrecision(18, 2);
            entity.Property(x => x.Items).HasColumnType("jsonb");
            entity.Property(x => x.FailureReason).HasMaxLength(512);

            entity.Property(x => x.RowVersion).IsConcurrencyToken();

            entity.Property(x => x.Items)
                .HasConversion(itemsConverter, itemsComparer)
                .HasColumnType("jsonb");
        });

        // Adds MassTransit Outbox, Inbox, and OutboxState tables to this DbContext
        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}