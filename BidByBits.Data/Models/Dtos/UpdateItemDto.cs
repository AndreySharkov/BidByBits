using System.ComponentModel.DataAnnotations;
using BidByBits.Data.Models;
using Microsoft.AspNetCore.Http;

namespace BidByBits.Data.Models.Dtos;

public class UpdateItemDto
{
    [Display(Name = "Title")]
    [StringLength(80, MinimumLength = 3, ErrorMessage = "The field {0} must be a string with a maximum length of {1} and a minimum length of {2}.")]
    public string? Title { get; set; }

    public string? Description { get; set; }
    public int? CategoryId { get; set; }
    public ItemCondition? Condition { get; set; }

    [Display(Name = "StartPrice")]
    [Range(0.01, 999999999, ErrorMessage = "The field {0} must be between {1} and {2}.")]
    public decimal? StartPrice { get; set; }
    public decimal? BuyItNowPrice { get; set; }
    public decimal? ReservePrice { get; set; }

    public bool? BuyItNowEnabled { get; set; }
    public bool? BestOfferEnabled { get; set; }

    public ShippingType? ShippingType { get; set; }
    public decimal? ShippingCost { get; set; }
    public bool? FreeShipping { get; set; }
    public string? PickupLocation { get; set; }
    public CostResponsible? ShippingCostResponsible { get; set; }
    public ReturnPolicyType? ReturnPolicy { get; set; }
    public int? ReturnDays { get; set; }
    public string? ShippingDetails { get; set; }

    public ItemStatus? Status { get; set; }

    public IFormFileCollection? Images { get; set; }
    public List<int>? RemoveImageIds { get; set; }
}
