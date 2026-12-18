using MassTransit;
using Microsoft.EntityFrameworkCore;
using ShopMicroservices.Payment.Api.Domain;
using ShopMicroservices.Payment.Api.Persistence;
using ShopMicroservices.Contracts;

namespace ShopMicroservices.Payment.Api.Messaging.Consumers;

// Dopasuj nazwy typów komend/zdarzeń do swoich klas w projekcie Contracts.
public sealed class ProcessPaymentConsumer(PaymentDbContext dbContext) : IConsumer<ProcessPaymentCommand>
{
    private const decimal MaxAutoApprovedAmount = 10_000m;

    public async Task Consume(ConsumeContext<ProcessPaymentCommand> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        var existing = await dbContext.PaymentTransactions
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.OrderId == msg.OrderId, ct);

        if (existing is not null)
        {
            await PublishOutcomeAsync(context, existing);
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var succeeded = msg.Amount <= MaxAutoApprovedAmount;

        var transaction = new PaymentTransaction
        {
            Id = NewId.NextGuid(),
            OrderId = msg.OrderId,
            Amount = msg.Amount,
            Status = succeeded ? PaymentStatus.Succeeded : PaymentStatus.Failed,
            FailureReason = succeeded ? null : "Amount exceeds limit",
            CreatedAt = now,
            ProcessedAt = now
        };

        dbContext.PaymentTransactions.Add(transaction);

        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            dbContext.ChangeTracker.Clear();

            var current = await dbContext.PaymentTransactions
                .AsNoTracking()
                .FirstAsync(t => t.OrderId == msg.OrderId, ct);

            await PublishOutcomeAsync(context, current);
            return;
        }

        await PublishOutcomeAsync(context, transaction);
    }

    private static Task PublishOutcomeAsync(ConsumeContext<ProcessPaymentCommand> context, PaymentTransaction transaction)
    {
        var orderId = transaction.OrderId;

        return transaction.Status == PaymentStatus.Succeeded
            ? context.Publish(new PaymentSucceededEvent(orderId))
            : context.Publish(new PaymentFailedEvent(orderId, transaction.FailureReason ?? "Payment declined"));
    }
}