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
        // Validate the bidder exists and is active
        var bidder = await _db.Users.FindAsync(bidderId);
        if (bidder is null || !bidder.IsActive)
            return (false, _localizer["Err_InvalidCredentials"], null);

        // Load the item WITHOUT its bid collection (avoids loading every bid row)
        var item = await _db.Items.FirstOrDefaultAsync(i => i.Id == itemId);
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
            return (false, _localizer["Err_BidMinAmount", $"лв {minBid:F2}"], null);

        // A bidder cannot outbid themselves — but only while their bid is
        // the live top bid. Once outbid they may re-enter the auction.
        // Bid amounts strictly increase (min-increment rule above), so a
        // bid whose amount equals CurrentHighestBid uniquely identifies
        // the current top bid; with zero bids the predicate is simply false.
        if (await _db.Bids.AnyAsync(b => b.ItemId == itemId && b.UserId == bidderId
                                              && b.Amount == item.CurrentHighestBid))
            return (false, _localizer["Err_AlreadyHighestBidder"], null);

        // Transaction: the guarded item UPDATE below is the concurrency gate.
        // It only succeeds if CurrentHighestBid is still the value we validated
        // against, so two concurrent bids can never both win and a higher bid
        // can never be overwritten by a lower one.
        await using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            var bid = new Bid
            {
                ItemId = itemId,
                UserId = bidderId,
                Amount = amount,
                PlacedAt = DateTime.UtcNow
            };
            _db.Bids.Add(bid);
            // ExecuteUpdate below bypasses the change tracker, so the bid row
            // must be flushed explicitly — otherwise it is silently discarded
            // when the scoped DbContext is disposed and only the item update
            // (raw SQL inside the transaction) gets committed.
            await _db.SaveChangesAsync();

            var rows = await _db.Items
                .Where(i => i.Id == itemId && i.CurrentHighestBid == item.CurrentHighestBid)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(i => i.CurrentHighestBid, amount)
                    .SetProperty(i => i.UpdatedAt, DateTime.UtcNow));

            if (rows == 0)
            {
                // Lost the race — roll back the bid insert and report the new minimum.
                await transaction.RollbackAsync();
                var current = await _db.Items
                    .Where(i => i.Id == itemId)
                    .Select(i => i.CurrentHighestBid)
                    .FirstOrDefaultAsync();
                var newMin = current > 0 ? current + 0.01m : amount;
                return (false, _localizer["Err_BidMinAmount", $"лв {newMin:F2}"], null);
            }

            // Reserve check (re-read so we act on committed state)
            var fresh = await _db.Items.FirstOrDefaultAsync(i => i.Id == itemId);
            if (fresh != null && fresh.ReservePrice.HasValue && !fresh.ReserveMet && amount >= fresh.ReservePrice.Value)
            {
                fresh.ReserveMet = true;
                await _db.SaveChangesAsync();
            }

            await transaction.CommitAsync();

            return (true, null, new BidDto
            {
                Id = bid.Id,
                ItemId = bid.ItemId,
                UserId = bid.UserId,
                UserName = bidder.DisplayName,
                Amount = amount,
                BidAt = bid.PlacedAt
            });
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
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
                UserName = b.User != null ? b.User.DisplayName : _localizer["Msg_UnknownUser"].Value,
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
