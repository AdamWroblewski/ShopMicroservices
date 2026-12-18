namespace ShopMicroservices.Catalog.Api.Domain
{
    public sealed class StockReservation
    {
        public Guid Id { get; set; }

        public Guid CheckoutId { get; set; }

        public DateTime CreatedAtUtc { get; set; }

        public DateTime? ReleasedAtUtc { get; set; }

        public ReservationStatus Status { get; set; }

        public List<StockReservationItem> Items { get; set; } = [];
    }
}
