namespace BuildingBlocks.Messaging.Events;

public class BasketCheckoutItem
{
    public Guid ProductId { get; set; }
    public int Quantity { get; set; }
    public decimal Price { get; set; }
}
