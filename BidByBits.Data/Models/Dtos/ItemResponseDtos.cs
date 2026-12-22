using BidByBits.Data.Models;

namespace BidByBits.Data.Models.Dtos;

public class ItemDetailDto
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
    public ItemCondition Condition { get; set; }
    public string? PrimaryImageUrl { get; set; }
    public int OwnerId { get; set; }
    public string OwnerDisplayName { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public DateTime? AuctionStart { get; set; }
    public DateTime? AuctionEnd { get; set; }
    public decimal CurrentHighestBid { get; set; }
    public int BidCount { get; set; }
    public ShippingType ShippingType { get; set; }
    public decimal ShippingCost { get; set; }
    public bool FreeShipping { get; set; }
    public string? PickupLocation { get; set; }
    public CostResponsible ShippingCostResponsible { get; set; }
    public ReturnPolicyType ReturnPolicy { get; set; }
    public int ReturnDays { get; set; }
    public string? ShippingDetails { get; set; }
    public ItemStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<ItemImageDto> Images { get; set; } = new();
    public List<BidHistoryDto> BidHistory { get; set; } = new();
}

public class ItemImageDto
{
    public int Id { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string AltText { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
}

public class CategoryTreeDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int? ParentId { get; set; }
    /// <summary>Active listings in this category and all of its subcategories.</summary>
    public int ItemCount { get; set; }
    public List<CategoryTreeDto> Children { get; set; } = new();
}

public class CategoryFlatDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ParentName { get; set; }
    /// <summary>
    /// Full display path from the root, e.g.
    /// "Electronics &gt; Cameras &amp; Photo &gt; Lenses &amp; Filters".
    /// </summary>
    public string Path { get; set; } = string.Empty;
}

public class CategorySuggestDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
}

/// <summary>Home-page highlights computed over the whole catalogue (not just
/// the newest page of listings): the flagship live auction plus the total
/// count of active auctions.</summary>
public class HomeHighlightsDto
{
    public ItemSummaryDto? LiveLot { get; set; }
    public int ActiveAuctionCount { get; set; }
}

public class ImageUploadResultDto
{
    public int ImageId { get; set; }
    public string Url { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
}

public class BidHistoryDto
{
    public int Id { get; set; }
    public string UserName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime PlacedAt { get; set; }
}

public class ItemListDto
{
    public List<ItemSummaryDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int TotalPages { get; set; }
}

public class ItemSummaryDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public decimal StartPrice { get; set; }
    public bool BuyItNowEnabled { get; set; }
    public decimal? BuyItNowPrice { get; set; }
    public ItemType Type { get; set; }
    public ItemCondition Condition { get; set; }
    public string? PrimaryImageUrl { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public decimal CurrentHighestBid { get; set; }
    public int BidCount { get; set; }
    public DateTime? AuctionEnd { get; set; }
    public ItemStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
}
