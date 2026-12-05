using BidByBits.Data.Models;

namespace BidByBits.Services.Bids;

public interface IBidService
{
    Task<(bool Success, string? Error, BidDto? Data)> PlaceBidAsync(int itemId, int bidderId, decimal amount);
    Task<(bool Success, string? Error, List<BidDto> Data)> GetItemBidsAsync(int itemId);
    Task<bool> IsItemAuctionActiveAsync(int itemId);
}
