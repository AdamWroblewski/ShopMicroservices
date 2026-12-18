namespace ShopMicroservices.Contracts;

public sealed record ProcessPaymentCommand(Guid OrderId, decimal Amount);

public sealed record PaymentSucceededEvent(Guid OrderId);

public sealed record PaymentFailedEvent(Guid OrderId, string Reason);