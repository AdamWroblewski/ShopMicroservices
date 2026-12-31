using MassTransit;
using Microsoft.EntityFrameworkCore;
using ShopMicroservices.Contracts;
using ShopMicroservices.Payment.Api.Domain;
using ShopMicroservices.Payment.Api.Persistence;

namespace ShopMicroservices.Payment.Api.Messaging.Consumers;

public sealed class ProcessPaymentConsumer(PaymentDbContext dbContext) : IConsumer<ProcessPayment>
{
    private const decimal MaxAutoApprovedAmount = 2_000m;

    public async Task Consume(ConsumeContext<ProcessPayment> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        var existing = await dbContext.PaymentTransactions
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.OrderId == msg.CheckoutId, ct);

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
            OrderId = msg.CheckoutId,
            Amount = msg.Amount,
            Status = succeeded ? PaymentStatus.Succeeded : PaymentStatus.Failed,
            FailureReason = succeeded ? null : $"Amount {msg.Amount} exceeds limit {MaxAutoApprovedAmount}.",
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
                .FirstAsync(t => t.OrderId == msg.CheckoutId, ct);

            await PublishOutcomeAsync(context, current);
            return;
        }

        await PublishOutcomeAsync(context, transaction);
    }

    private static Task PublishOutcomeAsync(ConsumeContext<ProcessPayment> context, PaymentTransaction transaction) =>
        transaction.Status == PaymentStatus.Succeeded
            ? context.Publish(new PaymentSucceeded(transaction.OrderId, transaction.Id))
            : context.Publish(new PaymentFailed(transaction.OrderId, transaction.FailureReason ?? "Payment declined"));
}