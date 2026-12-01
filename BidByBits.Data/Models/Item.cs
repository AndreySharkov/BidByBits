namespace BidByBits.Data.Models;

public class Item
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal StartPrice { get; set; }
    public bool BuyItNowEnabled { get; set; }
    public decimal? BuyItNowPrice { get; set; }
    public decimal? ReservePrice { get; set; }
    public bool ReserveMet { get; set; }
    public bool BestOfferEnabled { get; set; }
    public ItemType Type { get; set; }
    public ItemCondition Condition { get; set; } = ItemCondition.Other;
    public string? PrimaryImageUrl { get; set; }
    public int OwnerId { get; set; }
    public int CategoryId { get; set; }
    public DateTime? AuctionStart { get; set; }
    public DateTime? AuctionEnd { get; set; }
    public decimal CurrentHighestBid { get; set; }
    public ShippingType ShippingType { get; set; } = ShippingType.FlatRate;
    public decimal ShippingCost { get; set; }
    public bool FreeShipping { get; set; }
    public string? PickupLocation { get; set; }
    public CostResponsible ShippingCostResponsible { get; set; } = CostResponsible.Buyer;
    public ReturnPolicyType ReturnPolicy { get; set; } = ReturnPolicyType.NoReturns;
    public int ReturnDays { get; set; } = 30;
    public string? ShippingDetails { get; set; }
    public ItemStatus Status { get; set; } = ItemStatus.Active;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public User Owner { get; set; } = null!;
    public Category Category { get; set; } = null!;
    public ICollection<ItemImage> Images { get; set; } = new List<ItemImage>();
    public ICollection<Bid> Bids { get; set; } = new List<Bid>();
}
