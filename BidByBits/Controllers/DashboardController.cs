using BidByBits.Data.Models;
using BidByBits.Data.Models.Dtos;
using BidByBits.Services.Items;
using Microsoft.AspNetCore.Mvc;

namespace BidByBits.Controllers;

public class DashboardController : Controller
{
    private readonly IItemService _itemService;

    public DashboardController(IItemService itemService)
    {
        _itemService = itemService;
    }

    // GET: /dashboard/my-items
    public async Task<IActionResult> MyItems(string? status, int page = 1)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr)) return RedirectToAction("Login", "Auth");
        var userId = int.Parse(userIdStr);

        var pageSize = 20;
        var (success, error, data) = await _itemService.GetUserItemsAsync(userId, status, page, pageSize);

        if (!success)
            TempData["Error"] = error;

        ViewBag.StatusFilter = status;
        ViewBag.Items = data ?? new List<ItemSummaryDto>();
        ViewBag.TotalCount = data?.Count ?? 0;
        ViewBag.Page = page;
        ViewBag.PageSize = pageSize;
        ViewBag.TotalPages = (int)Math.Ceiling((data?.Count ?? 0) / (double)pageSize);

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
        if (string.IsNullOrEmpty(userIdStr)) return RedirectToAction("Login", "Auth");
        var userId = int.Parse(userIdStr);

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
        if (string.IsNullOrEmpty(userIdStr)) return RedirectToAction("Login", "Auth");
        var userId = int.Parse(userIdStr);

        var dto = new UpdateItemDto { Status = ItemStatus.Sold };
        var (success, error, _) = await _itemService.UpdateItemAsync(id, userId, dto);

        if (!success)
            TempData["Error"] = error;

        return RedirectToAction("MyItems");
    }
}
