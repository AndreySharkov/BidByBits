using BidByBits.Data;
using BidByBits.Data.Models;
using BidByBits.Data.Resources;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace BidByBits.Services.Bids;

public class BidService : IBidService
{
    private readonly ApplicationDbContext _db;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public BidService(ApplicationDbContext db, IStringLocalizer<SharedResource> localizer)
    {
        _db = db;
        _localizer = localizer;
    }

    public async Task<(bool Success, string? Error, BidDto? Data)> PlaceBidAsync(int itemId, int bidderId, decimal amount)
    {
        // Validate item exists and is an auction
        var item = await _db.Items
            .Include(i => i.Bids)
            .FirstOrDefaultAsync(i => i.Id == itemId);

        if (item is null)
            return (false, _localizer["Err_ItemNotFound"], null);

        if (item.Type != ItemType.Auction)
            return (false, _localizer["Err_NotAnAuction"], null);

        // Check if auction is active
        if (item.Status != ItemStatus.Active)
            return (false, _localizer["Err_AuctionNotActive"], null);

        if (item.AuctionEnd.HasValue && item.AuctionEnd.Value <= DateTime.UtcNow)
            return (false, _localizer["Err_AuctionEnded"], null);

        // Validate bidder is not the seller
        if (item.OwnerId == bidderId)
            return (false, _localizer["Err_CannotBidOwnItem"], null);

        // Validate amount is higher than current highest bid
        var minBid = item.CurrentHighestBid > 0 ? item.CurrentHighestBid + 0.01m : item.StartPrice;
        if (amount < minBid)
            return (false, _localizer["Err_BidMinAmount", $"${minBid:F2}"], null);

        // Create bid
        var bid = new Bid
        {
            ItemId = itemId,
            UserId = bidderId,
            Amount = amount,
            PlacedAt = DateTime.UtcNow
        };

        _db.Bids.Add(bid);

        // Update item's current highest bid
        item.CurrentHighestBid = amount;

        // Check reserve met
        if (item.ReservePrice.HasValue && !item.ReserveMet && amount >= item.ReservePrice.Value)
            item.ReserveMet = true;

        await _db.SaveChangesAsync();

        return (true, null, new BidDto
        {
            Id = bid.Id,
            ItemId = bid.ItemId,
            UserId = bid.UserId,
            UserName = bid.User?.DisplayName ?? "Unknown",
            Amount = bid.Amount,
            BidAt = bid.PlacedAt
        });
    }

    public async Task<(bool Success, string? Error, List<BidDto> Data)> GetItemBidsAsync(int itemId)
    {
        var bids = await _db.Bids
            .Where(b => b.ItemId == itemId)
            .OrderByDescending(b => b.PlacedAt)
            .Include(b => b.User)
            .Select(b => new BidDto
            {
                Id = b.Id,
                ItemId = b.ItemId,
                UserId = b.UserId,
                UserName = b.User != null ? b.User.DisplayName : "Unknown",
                Amount = b.Amount,
                BidAt = b.PlacedAt
            })
            .ToListAsync();

        return (true, null, bids);
    }

    public async Task<bool> IsItemAuctionActiveAsync(int itemId)
    {
        var item = await _db.Items.FindAsync(itemId);
        if (item is null || item.Type != ItemType.Auction || item.Status != ItemStatus.Active)
            return false;

        if (item.AuctionEnd.HasValue && item.AuctionEnd.Value <= DateTime.UtcNow)
            return false;

        return true;
    }
}
