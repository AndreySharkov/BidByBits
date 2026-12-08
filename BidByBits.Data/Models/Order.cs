namespace BidByBits.Data.Models;

public class Order
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public int BuyerId { get; set; }
    public int SellerId { get; set; }
    public decimal FinalPrice { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    public bool Paid { get; set; } = false;
    public bool Shipped { get; set; } = false;
    public string? TrackingNo { get; set; }
    public bool Refused { get; set; } = false;
    public string? ReturnProofUrl { get; set; }

    // Shipping (chosen by buyer at checkout)
    public string? ShippingName { get; set; }
    public string? ShippingPhone { get; set; }
    public string? ShippingCity { get; set; }
    public string? ShippingAddress { get; set; }
    public CourierPreference CourierPreference { get; set; } = CourierPreference.Econt;
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Prepaid;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public Item Item { get; set; } = null!;
    public User Buyer { get; set; } = null!;
    public User Seller { get; set; } = null!;
}
