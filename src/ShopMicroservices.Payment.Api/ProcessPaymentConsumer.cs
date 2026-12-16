namespace ShopMicroservices.Payment.Api;

using MassTransit;
using ShopMicroservices.Contracts;

public class ProcessPaymentConsumer(ILogger<ProcessPaymentConsumer> logger) : IConsumer<ProcessPayment>
{
    public async Task Consume(ConsumeContext<ProcessPayment> context)
    {
        var msg = context.Message;

        if (msg.Amount > 2000m)
        {
            logger.LogWarning(
                "Payment rejected for CheckoutId={CheckoutId}, amount={Amount} (> 2000)",
                msg.CheckoutId,
                msg.Amount);

            await context.Publish(new PaymentFailed(msg.CheckoutId, "The amount exceeds the payment limit (2000)."));
            return;
        }

        var transactionId = Guid.NewGuid();
        logger.LogInformation(
            "Payment approved for CheckoutId={CheckoutId}, TransactionId={TransactionId}, amount={Amount}",
            msg.CheckoutId,
            transactionId,
            msg.Amount);

        await context.Publish(new PaymentSucceeded(msg.CheckoutId, transactionId));
    }
}