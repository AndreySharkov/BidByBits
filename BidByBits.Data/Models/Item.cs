namespace BidByBits.Data.Models;

public class Item
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal StartPrice { get; set; }
    public decimal? BuyItNowPrice { get; set; }       // optional: immediate purchase price (auction or fixed)
    public decimal? ReservePrice { get; set; }         // optional: minimum auction price
    public bool ReserveMet { get; set; }               // whether reserve has been met
    public bool BestOfferEnabled { get; set; }         // accept offers below asking
    public ItemType Type { get; set; }                 // Auction or FixedPrice
    public ItemCondition Condition { get; set; } = ItemCondition.Other;

    // Image storage — multiple images per item (see ItemImage)
    public string? PrimaryImageUrl { get; set; }       // first/main image URL

    public int OwnerId { get; set; }
    public int CategoryId { get; set; }

    // Auction settings
    public DurationOption Duration { get; set; } = DurationOption.SevenDays;
    public DateTime? AuctionStart { get; set; }        // when auction starts (null = starts now)
    public DateTime? AuctionEnd { get; set; }          // when auction ends
    public decimal CurrentHighestBid { get; set; }      // highest bid amount

    // Shipping & returns
    public ShippingType ShippingType { get; set; } = ShippingType.FlatRate;
    public decimal ShippingCost { get; set; }
    public bool FreeShipping { get; set; }
    public ReturnPolicyType ReturnPolicy { get; set; } = ReturnPolicyType.NoReturns;
    public int ReturnDays { get; set; } = 30;          // days to return within
    public string? ShippingDetails { get; set; }       // free-text shipping info

    // Status & metadata
    public ItemStatus Status { get; set; } = ItemStatus.Active;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public User Owner { get; set; } = null!;
    public Category Category { get; set; } = null!;
    public ICollection<ItemImage> Images { get; set; } = new List<ItemImage>();
    public ICollection<Bid> Bids { get; set; } = new List<Bid>();
}
