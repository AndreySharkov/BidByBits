using BidByBits.Data.Models;
using BidByBits.Data.Models.Dtos;
using BidByBits.Data.Resources;
using BidByBits.Services.Items;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace BidByBits.Controllers;

public class DashboardController : Controller
{
    private readonly IItemService _itemService;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public DashboardController(IItemService itemService, IStringLocalizer<SharedResource> localizer)
    {
        _itemService = itemService;
        _localizer = localizer;
    }

    // GET: /dashboard/my-items
    public async Task<IActionResult> MyItems(string? status, int page = 1)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
            return RedirectToAction("Login", "Auth");

        var pageSize = 20;
        var (success, error, data) = await _itemService.GetUserItemsAsync(userId, status, page, pageSize);

        if (!success)
            TempData["Error"] = error;

        ViewBag.StatusFilter = status;
        ViewBag.Items = data?.Items ?? new List<ItemSummaryDto>();
        ViewBag.TotalCount = data?.TotalCount ?? 0;
        ViewBag.Page = data?.Page ?? page;
        ViewBag.PageSize = pageSize;
        ViewBag.TotalPages = data?.TotalPages ?? 0;

        // SoldItems reuses the MyItems view (it just pre-filters to Sold)
        return View("MyItems");
    }

    // GET: /dashboard/sold-items
    public async Task<IActionResult> SoldItems(int page = 1)
    {
        return await MyItems("Sold", page);
    }

    // POST: /dashboard/cancel/{id}
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelItem(int id)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
            return RedirectToAction("Login", "Auth");

        var dto = new UpdateItemDto { Status = ItemStatus.Cancelled };
        var (success, error, _) = await _itemService.UpdateItemAsync(id, userId, dto);

        if (!success)
            TempData["Error"] = error;

        return RedirectToAction("MyItems");
    }

    // POST: /dashboard/sell/{id} - mark as sold (for auction winners)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkSold(int id)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
            return RedirectToAction("Login", "Auth");

        var (success, error, item) = await _itemService.GetItemAsync(id);
        if (!success || item is null)
        {
            TempData["Error"] = _localizer["Err_ItemNotFound"];
            return RedirectToAction("MyItems");
        }

        if (item.OwnerId != userId)
        {
            TempData["Error"] = _localizer["Err_NotOwner"];
            return RedirectToAction("MyItems");
        }

        if (item.Type == ItemType.Auction && item.Status == ItemStatus.Active)
        {
            // Auctions are finalized automatically when they expire: the item
            // becomes Expired and a tracked order is created for the winner.
            TempData["Error"] = _localizer["Msg_AuctionEnded"];
            return RedirectToAction("MyItems");
        }

        var dto = new UpdateItemDto { Status = ItemStatus.Sold };
        var (soldSuccess, soldError, _) = await _itemService.UpdateItemAsync(id, userId, dto);

        if (!soldSuccess)
            TempData["Error"] = soldError;

        return RedirectToAction("MyItems");
    }
}
