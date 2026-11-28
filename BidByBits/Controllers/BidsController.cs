using BidByBits.Data.Models;
using BidByBits.Services.Bids;
using BidByBits.Services.Items;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BidByBits.Controllers;

public class BidsController : Controller
{
    private readonly IBidService _bidService;
    private readonly IItemService _itemService;

    public BidsController(IBidService bidService, IItemService itemService)
    {
        _bidService = bidService;
        _itemService = itemService;
    }

    // GET: /bids/place/{id}
    [HttpGet("place/{id}")]
    public async Task<IActionResult> PlaceBid(int id)
    {
        var userId = int.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "0");
        if (userId == 0) return RedirectToAction("Login", "Auth");

        // Check if user can bid on this item
        var isAuctionActive = await _bidService.IsItemAuctionActiveAsync(id);
        if (!isAuctionActive)
            return NotFound();

        var (success, _, data) = await _itemService.GetItemAsync(id);
        if (!success || data is null)
            return NotFound();

        // Seller can't bid on their own item
        if (data.OwnerId == userId)
        {
            TempData["Error"] = "You cannot bid on your own items.";
            return RedirectToAction("Detail", "Items", new { id });
        }

        var minBid = data.CurrentHighestBid > 0 ? data.CurrentHighestBid + 0.01m : data.StartPrice;

        ViewBag.MinBid = minBid;
        ViewBag.ItemTitle = data.Title;
        ViewBag.CurrentHighestBid = data.CurrentHighestBid;
        ViewBag.AuctionEnd = data.AuctionEnd;

        return View(new PlaceBidViewModel { ItemId = id, Amount = minBid });
    }

    // POST: /bids/place/{id}
    [HttpPost("place/{id}")]
    public async Task<IActionResult> PlaceBid(int id, [FromBody] PlaceBidRequest model)
    {
        var userId = int.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "0");
        if (userId == 0) return Unauthorized();

        if (model.Amount <= 0)
            return BadRequest(new { error = "Invalid bid amount." });

        var (success, error, data) = await _bidService.PlaceBidAsync(id, userId, model.Amount);
        if (!success)
            return BadRequest(new { error });

        return Ok(new { success = true, message = "Bid placed successfully!", newAmount = data!.Amount });
    }

    // GET: /bids/item/{id}
    public async Task<IActionResult> ItemBids(int id)
    {
        var (success, _, bids) = await _bidService.GetItemBidsAsync(id);
        if (!success)
            return NotFound();

        ViewBag.Bids = bids;
        return View(bids);
    }
}

public class PlaceBidViewModel
{
    public int ItemId { get; set; }
    public decimal Amount { get; set; }
}

public class PlaceBidRequest
{
    public decimal Amount { get; set; }
}
