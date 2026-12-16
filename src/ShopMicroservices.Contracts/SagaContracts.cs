namespace ShopMicroservices.Contracts;

public record ReserveStock(
    Guid CheckoutId,
    IReadOnlyList<BasketItemContract> Items);

public record ReleaseStock(
    Guid CheckoutId,
    IReadOnlyList<BasketItemContract> Items,
    string Reason);

public record ProcessPayment(
    Guid CheckoutId,
    string CustomerId,
    decimal Amount);

public record StockReserved(Guid CheckoutId);

public record StockReservationFailed(Guid CheckoutId, string Reason);

public record PaymentSucceeded(Guid CheckoutId, Guid TransactionId);

public record PaymentFailed(Guid CheckoutId, string Reason);