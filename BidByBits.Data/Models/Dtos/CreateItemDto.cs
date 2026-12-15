using System.ComponentModel.DataAnnotations;
using BidByBits.Data.Models;
using Microsoft.AspNetCore.Http;

namespace BidByBits.Data.Models.Dtos;

public class CreateItemDto
{
    [Display(Name = "Title")]
    [Required(ErrorMessage = "The {0} field is required.")]
    [StringLength(80, MinimumLength = 3, ErrorMessage = "The field {0} must be a string with a maximum length of {1} and a minimum length of {2}.")]
    public string Title { get; set; } = string.Empty;

    [Display(Name = "Description")]
    [Required(ErrorMessage = "The {0} field is required.")]
    public string Description { get; set; } = string.Empty;

    [Required]
    public int CategoryId { get; set; }

    [Required]
    public ItemType Type { get; set; }

    [Required]
    public ItemCondition Condition { get; set; }

    [Display(Name = "StartPrice")]
    [Required]
    [Range(0.01, 999999999, ErrorMessage = "The field {0} must be between {1} and {2}.")]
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
