using BidByBits.Data.Models;
using BidByBits.Data.Models.Dtos;

namespace BidByBits.Models.ViewModels;

public class EditItemViewModel
{
    public string? Title { get; set; }
    public string? Description { get; set; }
    public int? CategoryId { get; set; }
    public ItemCondition? Condition { get; set; }
    public decimal? StartPrice { get; set; }
    public bool? BuyItNowEnabled { get; set; }
    public decimal? BuyItNowPrice { get; set; }
    public decimal? ReservePrice { get; set; }
    public bool? BestOfferEnabled { get; set; }
    public ShippingType? ShippingType { get; set; }
    public decimal? ShippingCost { get; set; }
    public bool? FreeShipping { get; set; }
    public string? PickupLocation { get; set; }
    public CostResponsible? ShippingCostResponsible { get; set; }
    public ReturnPolicyType? ReturnPolicy { get; set; }
    public int? ReturnDays { get; set; }
    public string? ShippingDetails { get; set; }

    // Image management
    public string? PrimaryImageUrl { get; set; }
    public List<ItemImageDto> ExistingImages { get; set; } = new();
    public List<int> RemoveImageIds { get; set; } = new();
}
