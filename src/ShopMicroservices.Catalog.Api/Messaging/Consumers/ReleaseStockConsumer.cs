namespace ShopMicroservices.Catalog.Api.Messaging.Consumers;

using MassTransit;
using Microsoft.EntityFrameworkCore;
using ShopMicroservices.Catalog.Api.Domain;
using ShopMicroservices.Catalog.Api.Persistance;
using ShopMicroservices.Contracts;

public sealed class ReleaseStockConsumer(CatalogDbContext dbContext) : IConsumer<ReleaseStock>
{
    public async Task Consume(ConsumeContext<ReleaseStock> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        var reservation = await dbContext.StockReservations
            .Include(r => r.Items)
            .FirstOrDefaultAsync(r => r.CheckoutId == msg.CheckoutId, ct);

        if (reservation?.Status == ReservationStatus.Released)
        {
            return;
        }

        var itemsToRelease = reservation?.Items.Count > 0
            ? reservation.Items.Select(i => (i.ProductId, i.Quantity)).ToList()
            : msg.Items.Select(i => (i.ProductId, i.Quantity)).ToList();

        if (itemsToRelease.Count > 0)
        {
            var productIds = itemsToRelease.Select(i => i.ProductId).Distinct().ToList();
            var products = await dbContext.Products
                .Where(p => productIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, ct);

            foreach (var (productId, quantity) in itemsToRelease)
            {
                if (products.TryGetValue(productId, out var product))
                {
                    product.StockQuantity += quantity;
                }
            }
        }

        if (reservation is not null)
        {
            reservation.Status = ReservationStatus.Released;
            reservation.ReleasedAtUtc = DateTime.UtcNow;
        }

        await dbContext.SaveChangesAsync(ct);
    }
}