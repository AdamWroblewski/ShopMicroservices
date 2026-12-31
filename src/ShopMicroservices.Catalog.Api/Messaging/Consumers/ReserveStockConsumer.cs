using MassTransit;
using Microsoft.EntityFrameworkCore;
using ShopMicroservices.Catalog.Api.Domain;
using ShopMicroservices.Catalog.Api.Persistance;
using ShopMicroservices.Contracts;

namespace ShopMicroservices.Catalog.Api.Messaging.Consumers;

public sealed class ReserveStockConsumer(
    CatalogDbContext dbContext,
    ILogger<ReserveStockConsumer> logger) : IConsumer<ReserveStock>
{
    public async Task Consume(ConsumeContext<ReserveStock> context)
    {
        var message = context.Message;

        // 1. Domain idempotency check: was stock already reserved for this order?
        var existingReservation = await dbContext.StockReservations
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.CheckoutId == message.CheckoutId, context.CancellationToken);

        if (existingReservation is not null)
        {
            logger.LogInformation(
                "Stock already reserved for OrderId {OrderId}, republishing StockReserved idempotently.",
                message.CheckoutId);

            await context.Publish(new StockReserved(message.CheckoutId), context.CancellationToken);
            return;
        }

        // 2. Apply stock changes and persist reservation atomically
        foreach (var item in message.Items)
        {
            var product = await dbContext.Products
                .FirstOrDefaultAsync(x => x.Id == item.ProductId, context.CancellationToken);

            if (product is null || product.StockQuantity < item.Quantity)
            {
                await context.Publish(
                    new StockReservationFailed(message.CheckoutId, $"Insufficient stock for product {item.ProductId}."),
                    context.CancellationToken);
                return;
            }

            product.StockQuantity -= item.Quantity;
        }

        dbContext.StockReservations.Add(new StockReservation
        {
            Id = Guid.NewGuid(),
            CheckoutId = message.CheckoutId,
            CreatedAtUtc = DateTime.UtcNow,
            Status = ReservationStatus.Reserved,
            Items = message.Items.Select(i => new StockReservationItem
            {
                Id = Guid.NewGuid(),
                ProductId = i.ProductId,
                Quantity = i.Quantity
            }).ToList()
        });

        await dbContext.SaveChangesAsync(context.CancellationToken);

        await context.Publish(new StockReserved(message.CheckoutId), context.CancellationToken);
    }
}