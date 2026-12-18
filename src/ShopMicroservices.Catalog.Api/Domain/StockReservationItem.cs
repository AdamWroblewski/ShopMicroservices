namespace ShopMicroservices.Catalog.Api.Domain;

public sealed class StockReservationItem
{
    public Guid Id { get; set; }

    public Guid StockReservationId { get; set; }

    public Guid ProductId { get; set; }

    public int Quantity { get; set; }
}
