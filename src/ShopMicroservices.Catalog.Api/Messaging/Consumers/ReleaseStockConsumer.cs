namespace ShopMicroservices.Catalog.Api.Messaging.Consumers;

using MassTransit;
using Microsoft.EntityFrameworkCore;
using ShopMicroservices.Catalog.Api.Domain;
using ShopMicroservices.Catalog.Api.Persistance;
using ShopMicroservices.Contracts;

public sealed class ReleaseStockConsumer(CatalogDbContext dbContext) : IConsumer<ReleaseStockCommand>
{
    public async Task Consume(ConsumeContext<ReleaseStockCommand> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        var reservation = await dbContext.StockReservations
            .Include(r => r.Items)
            .FirstOrDefaultAsync(r => r.CheckoutId == msg.OrderId, ct);

        if (reservation is null || reservation.Status == ReservationStatus.Released)
        {
            return;
        }

        if (reservation.Items.Count > 0)
        {
            var productIds = reservation.Items
                .Select(i => i.ProductId)
                .Distinct()
                .ToList();

            var products = await dbContext.Products
                .Where(p => productIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, ct);

            foreach (var item in reservation.Items)
            {
                if (products.TryGetValue(item.ProductId, out var product))
                {
                    product.StockQuantity += item.Quantity;
                }
            }
        }

        reservation.Status = ReservationStatus.Released;
        reservation.ReleasedAtUtc = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(ct);
    }
}