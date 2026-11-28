using BidByBits.Data.Models;

namespace BidByBits.Services.Bids;

public interface IBidService
{
    Task<(bool Success, string? Error, BidDto? Data)> PlaceBidAsync(int itemId, int bidderId, decimal amount);
    Task<(bool Success, string? Error, List<BidDto> Data)> GetItemBidsAsync(int itemId);
    Task<bool> IsItemAuctionActiveAsync(int itemId);
}

public class BidDto
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public int UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime BidAt { get; set; }
}
