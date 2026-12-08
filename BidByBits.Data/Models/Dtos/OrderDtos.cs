using BidByBits.Data.Models;

namespace BidByBits.Data.Models.Dtos;

public class OrderSummaryDto
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public string ItemTitle { get; set; } = string.Empty;
    public string? ItemImageUrl { get; set; }
    public decimal FinalPrice { get; set; }
    public OrderStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public string BuyerDisplayName { get; set; } = string.Empty;
    public string SellerDisplayName { get; set; } = string.Empty;
}

public class OrderDetailDto : OrderSummaryDto
{
    public int BuyerId { get; set; }
    public int SellerId { get; set; }
    public bool Paid { get; set; }
    public bool Shipped { get; set; }
    public string? TrackingNo { get; set; }

    // Shipping & payment (chosen by buyer at checkout)
    public string? ShippingName { get; set; }
    public string? ShippingPhone { get; set; }
    public string? ShippingCity { get; set; }
    public string? ShippingAddress { get; set; }
    public CourierPreference CourierPreference { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
}

public class CheckoutRequestDto
{
    public string? ShippingName { get; set; }
    public string? ShippingPhone { get; set; }
    public string? ShippingCity { get; set; }
    public string? ShippingAddress { get; set; }
    public CourierPreference CourierPreference { get; set; } = CourierPreference.Econt;
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Prepaid;
}
