using MassTransit;
using ShopMicroservices.Contracts;

namespace ShopMicroservices.Ordering.Api;

public class OrderCheckoutState : SagaStateMachineInstance
{
    public Guid CorrelationId { get; set; }
    public string CurrentState { get; set; } = string.Empty;

    public string CustomerId { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public List<BasketItemContract> Items { get; set; } = [];
    public Guid? PaymentTransactionId { get; set; }
    public string? FailureReason { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public class OrderCheckoutSaga : MassTransitStateMachine<OrderCheckoutState>
{
    public OrderCheckoutSaga()
    {
        InstanceState(x => x.CurrentState);

        Event(() => CheckoutStarted, x => x.CorrelateById(m => m.Message.CheckoutId));
        Event(() => StockReserved, x => x.CorrelateById(m => m.Message.CheckoutId));
        Event(() => StockReservationFailed, x => x.CorrelateById(m => m.Message.CheckoutId));
        Event(() => PaymentSucceeded, x => x.CorrelateById(m => m.Message.CheckoutId));
        Event(() => PaymentFailed, x => x.CorrelateById(m => m.Message.CheckoutId));

        Initially(
            When(CheckoutStarted)
                .Then(ctx =>
                {
                    ctx.Saga.CustomerId = ctx.Message.CustomerId;
                    ctx.Saga.TotalAmount = ctx.Message.TotalAmount;
                    ctx.Saga.Items = ctx.Message.Items.ToList();
                    ctx.Saga.CreatedAtUtc = ctx.Message.CreatedAtUtc;
                    ctx.Saga.UpdatedAtUtc = DateTime.UtcNow;
                })
                .Publish(ctx => new ReserveStock(ctx.Saga.CorrelationId, ctx.Saga.Items))
                .TransitionTo(AwaitingStockReservation));

        During(AwaitingStockReservation,
            When(StockReserved)
                .Then(ctx => ctx.Saga.UpdatedAtUtc = DateTime.UtcNow)
                .Publish(ctx => new ProcessPayment(ctx.Saga.CorrelationId, ctx.Saga.CustomerId, ctx.Saga.TotalAmount))
                .TransitionTo(AwaitingPayment),

            When(StockReservationFailed)
                .Then(ctx =>
                {
                    ctx.Saga.FailureReason = ctx.Message.Reason;
                    ctx.Saga.UpdatedAtUtc = DateTime.UtcNow;
                })
                .TransitionTo(Faulted));

        During(AwaitingPayment,
            When(PaymentSucceeded)
                .Then(ctx =>
                {
                    ctx.Saga.PaymentTransactionId = ctx.Message.TransactionId;
                    ctx.Saga.UpdatedAtUtc = DateTime.UtcNow;
                })
                .TransitionTo(Completed),

            When(PaymentFailed)
                .Then(ctx =>
                {
                    ctx.Saga.FailureReason = ctx.Message.Reason;
                    ctx.Saga.UpdatedAtUtc = DateTime.UtcNow;
                })
                .Publish(ctx => new ReleaseStock(
                    ctx.Saga.CorrelationId,
                    ctx.Saga.Items,
                    $"Payment failed: {ctx.Message.Reason}"))
                .TransitionTo(Cancelled));

        SetCompletedWhenFinalized();
    }

    public State AwaitingStockReservation { get; private set; } = null!;
    public State AwaitingPayment { get; private set; } = null!;
    public State Completed { get; private set; } = null!;
    public State Cancelled { get; private set; } = null!;
    public State Faulted { get; private set; } = null!;

    public Event<CheckoutStarted> CheckoutStarted { get; private set; } = null!;
    public Event<StockReserved> StockReserved { get; private set; } = null!;
    public Event<StockReservationFailed> StockReservationFailed { get; private set; } = null!;
    public Event<PaymentSucceeded> PaymentSucceeded { get; private set; } = null!;
    public Event<PaymentFailed> PaymentFailed { get; private set; } = null!;
}