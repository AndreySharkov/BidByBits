using System.ComponentModel.DataAnnotations;
using BidByBits.Data.Models;

namespace BidByBits.Models.Dtos;

public class CreateItemDto
{
    [Required]
    [StringLength(80, MinimumLength = 3)]
    public string Title { get; set; } = string.Empty;

    [Required]
    public string Description { get; set; } = string.Empty;

    [Required]
    public int CategoryId { get; set; }

    [Required]
    public ItemType Type { get; set; }  // Auction or FixedPrice

    [Required]
    public ItemCondition Condition { get; set; }

    // Pricing
    [Required]
    [Range(0.01, 999999999)]
    public decimal StartPrice { get; set; }

    public decimal? BuyItNowPrice { get; set; }  // optional: buy now price (auction or fixed)
    public decimal? ReservePrice { get; set; }   // optional: minimum auction price

    public bool BestOfferEnabled { get; set; }

    // Auction settings
    [Required]
    public DurationOption Duration { get; set; } = DurationOption.SevenDays;

    // Shipping & returns
    public ShippingType ShippingType { get; set; } = ShippingType.FlatRate;
    public decimal ShippingCost { get; set; }
    public bool FreeShipping { get; set; }
    public ReturnPolicyType ReturnPolicy { get; set; } = ReturnPolicyType.NoReturns;
    public int ReturnDays { get; set; } = 30;
    public string? ShippingDetails { get; set; }

    // Images (filenames — uploaded separately via multipart)
    public IFormFileCollection? Images { get; set; }
}

public class UpdateItemDto
{
    [StringLength(80, MinimumLength = 3)]
    public string? Title { get; set; }

    public string? Description { get; set; }
    public int? CategoryId { get; set; }
    public ItemCondition? Condition { get; set; }

    [Range(0.01, 999999999)]
    public decimal? StartPrice { get; set; }
    public decimal? BuyItNowPrice { get; set; }
    public decimal? ReservePrice { get; set; }

    public bool? BestOfferEnabled { get; set; }
    public DurationOption? Duration { get; set; }

    public ShippingType? ShippingType { get; set; }
    public decimal? ShippingCost { get; set; }
    public bool? FreeShipping { get; set; }
    public ReturnPolicyType? ReturnPolicy { get; set; }
    public int? ReturnDays { get; set; }
    public string? ShippingDetails { get; set; }

    // Status transitions
    public ItemStatus? Status { get; set; }

    public IFormFileCollection? Images { get; set; }
    public List<int>? RemoveImageIds { get; set; }  // IDs of images to delete
}
