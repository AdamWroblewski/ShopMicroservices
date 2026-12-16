namespace ShopMicroservices.Contracts
{
    public record BasketItemContract(
        Guid ProductId,
        string ProductName,
        decimal UnitPrice,
        int Quantity);

    public record CheckoutStarted(
        Guid CheckoutId,
        string CustomerId,
        IReadOnlyList<BasketItemContract> Items,
        decimal TotalAmount,
        DateTime CreatedAtUtc);
}
