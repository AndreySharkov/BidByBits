using System.ComponentModel.DataAnnotations;
using BidByBits.Data.Models;
using Microsoft.AspNetCore.Http;

namespace BidByBits.Data.Models.Dtos;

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
    public ItemType Type { get; set; }

    [Required]
    public ItemCondition Condition { get; set; }

    [Required]
    [Range(0.01, 999999999)]
    public decimal StartPrice { get; set; }

    public bool BuyItNowEnabled { get; set; }
    public decimal? BuyItNowPrice { get; set; }
    public decimal? ReservePrice { get; set; }

    public bool BestOfferEnabled { get; set; }

    public ShippingType ShippingType { get; set; } = ShippingType.FlatRate;
    public decimal ShippingCost { get; set; }
    public bool FreeShipping { get; set; }
    public string? PickupLocation { get; set; }
    public CostResponsible ShippingCostResponsible { get; set; } = CostResponsible.Buyer;
    public ReturnPolicyType ReturnPolicy { get; set; } = ReturnPolicyType.NoReturns;
    public int ReturnDays { get; set; } = 30;
    public string? ShippingDetails { get; set; }

    public IFormFileCollection? Images { get; set; }
}
