using BidByBits.Data.Models;
using BidByBits.Services.Bids;
using BidByBits.Services.Items;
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
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr)) return RedirectToAction("Login", "Auth");
        var userId = int.Parse(userIdStr);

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

    // POST: /bids/place/{id} — form-based (MVC)
    [HttpPost("place/{id}")]
    public async Task<IActionResult> PlaceBid(int id, IFormCollection form)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr)) return RedirectToAction("Login", "Auth");
        var userId = int.Parse(userIdStr);

        if (!decimal.TryParse(form["Amount"], out var amount) || amount <= 0)
        {
            TempData["Error"] = "Invalid bid amount.";
            return RedirectToAction("Detail", "Items", new { id });
        }

        var (success, error, data) = await _bidService.PlaceBidAsync(id, userId, amount);
        if (!success)
        {
            TempData["Error"] = error ?? "Failed to place bid.";
            return RedirectToAction("Detail", "Items", new { id });
        }

        TempData["Success"] = $"Bid placed successfully! New highest bid: ${data!.Amount:F2}";
        return RedirectToAction("Detail", "Items", new { id });
    }

    // GET: /bids/item/{id} — JSON API for XHR (legacy)
    [HttpGet("item/{id}")]
    public async Task<IActionResult> ItemBids(int id)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr)) return Unauthorized();
        
        var (success, _, bids) = await _bidService.GetItemBidsAsync(id);
        if (!success)
            return NotFound();

        return Json(bids);
    }
}

public class PlaceBidViewModel
{
    public int ItemId { get; set; }
    public decimal Amount { get; set; }
}
