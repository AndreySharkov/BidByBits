using BidByBits.Data.Models;
using BidByBits.Data.Resources;
using BidByBits.Models.ViewModels;
using BidByBits.Services.Bids;
using BidByBits.Services.Items;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace BidByBits.Controllers;

public class BidsController : Controller
{
    private readonly IBidService _bidService;
    private readonly IItemService _itemService;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public BidsController(IBidService bidService, IItemService itemService, IStringLocalizer<SharedResource> localizer)
    {
        _bidService = bidService;
        _itemService = itemService;
        _localizer = localizer;
    }

    // GET: /bids/place/{id}
    [HttpGet("place/{id}")]
    public async Task<IActionResult> PlaceBid(int id)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
            return RedirectToAction("Login", "Auth");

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
            TempData["Error"] = _localizer["Err_CannotBidOwnItem"].Value;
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
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PlaceBid(int id, IFormCollection form)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
            return RedirectToAction("Login", "Auth");

        if (!decimal.TryParse(form["Amount"], out var amount) || amount <= 0)
        {
            TempData["Error"] = _localizer["Msg_InvalidBidAmount"].Value;
            return RedirectToAction("Detail", "Items", new { id });
        }

        var (success, error, data) = await _bidService.PlaceBidAsync(id, userId, amount);
        if (!success)
        {
            TempData["Error"] = error ?? _localizer["Msg_FailedPlaceBid"];
            return RedirectToAction("Detail", "Items", new { id });
        }

        TempData["Success"] = _localizer["Msg_BidPlaced", $"лв {data!.Amount:F2}"].Value;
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
