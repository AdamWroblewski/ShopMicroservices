namespace ShopMicroservices.Catalog.Api;

using MassTransit;
using ShopMicroservices.Contracts;

public class ReleaseStockConsumer(ILogger<ReleaseStockConsumer> logger) : IConsumer<ReleaseStock>
{
    public Task Consume(ConsumeContext<ReleaseStock> context)
    {
        var msg = context.Message;
        logger.LogInformation(
            "Kompensacja: zwolniono zarezerwowany towar dla CheckoutId={CheckoutId}. Powód: {Reason}",
            msg.CheckoutId,
            msg.Reason);

        return Task.CompletedTask;
    }
}