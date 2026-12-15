using BidByBits.Data.Models;
using BidByBits.Data.Models.Dtos;
using BidByBits.Data.Resources;
using BidByBits.Models.ViewModels;
using BidByBits.Services.Items;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace BidByBits.Controllers;

public class ItemsController : Controller
{
    private readonly IItemService _itemService;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public ItemsController(IItemService itemService, IStringLocalizer<SharedResource> localizer)
    {
        _itemService = itemService;
        _localizer = localizer;
    }

    // GET: /items - Browse/search all active items
    public async Task<IActionResult> Browse(
        string? q,
        int? categoryId,
        ItemType? type,
        ItemCondition? condition,
        decimal? minPrice,
        decimal? maxPrice,
        bool? bestOffer,
        string? sortBy = "newest",
        int page = 1)
    {
        var pageSize = 20;
        var (success, error, data) = await _itemService.SearchItemsAsync(
            q, categoryId, type, condition, minPrice, maxPrice, bestOffer, sortBy, page, pageSize);

        if (!success)
            TempData["Error"] = error;

        ViewBag.SearchQuery = q;
        ViewBag.SelectedCategory = categoryId;
        ViewBag.SelectedType = type;
        ViewBag.SelectedCondition = condition;
        ViewBag.MinPrice = minPrice;
        ViewBag.MaxPrice = maxPrice;
        ViewBag.BestOfferOnly = bestOffer;
        ViewBag.SortBy = sortBy;

        // Pagination metadata (previously discarded, which hid totals and paging)
        ViewBag.TotalCount = data?.TotalCount ?? 0;
        ViewBag.Page = data?.Page ?? page;
        ViewBag.TotalPages = data?.TotalPages ?? 0;

        // Categories for the filter sidebar
        ViewBag.Categories = await _itemService.GetAllCategoriesFlatAsync();

        return View(data?.Items ?? new List<ItemSummaryDto>());
    }

    // GET: /items/detail/{id}
    public async Task<IActionResult> Detail(int id)
    {
        var (success, error, data) = await _itemService.GetItemAsync(id);
        if (!success)
            return NotFound();

        ViewBag.Item = data;
        return View(data);
    }

    // GET: /items/create
    public async Task<IActionResult> Create()
    {
        var categories = await _itemService.GetAllCategoriesFlatAsync();
        ViewBag.Categories = categories;
        return View(new CreateItemDto());
    }

    // POST: /items/create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateItemDto dto, IFormFileCollection? images)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
            return RedirectToAction("Login", "Auth");

        dto.Images = images;

        if (!ModelState.IsValid)
        {
            // Surface DataAnnotation validation (title/description/price range) —
            // the service only checks owner/category/prices, so without this a
            // crafted POST could persist an empty title or description.
            ViewBag.Categories = await _itemService.GetAllCategoriesFlatAsync();
            return View(dto);
        }

        var (success, error, data) = await _itemService.CreateItemAsync(userId, dto);
        if (!success)
        {
            TempData["Error"] = error;
            var categories = await _itemService.GetAllCategoriesFlatAsync();
            ViewBag.Categories = categories;
            return View(dto);
        }

        TempData["Success"] = _localizer["Msg_ItemCreated"].Value;
        return RedirectToAction("Detail", new { id = data!.Id });
    }

    // GET: /items/edit/{id}
    public async Task<IActionResult> Edit(int id)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
            return RedirectToAction("Login", "Auth");

        var (success, error, data) = await _itemService.GetItemAsync(id);
        if (!success || data is null)
            return NotFound();

        if (data.OwnerId != userId)
            return Forbid();

        if (data.Status == ItemStatus.Sold || data.Status == ItemStatus.Cancelled)
        {
            TempData["Error"] = _localizer["Msg_CannotEditSoldItem"].Value;
            return RedirectToAction("MyItems", "Dashboard");
        }

        var categories = await _itemService.GetAllCategoriesFlatAsync();
        ViewBag.Categories = categories;
        ViewBag.ItemId = id;
        return View(new EditItemViewModel
        {
            Title = data.Title,
            Description = data.Description,
            CategoryId = data.CategoryId,
            Condition = data.Condition,
            StartPrice = data.StartPrice,
            BuyItNowEnabled = data.BuyItNowEnabled,
            BuyItNowPrice = data.BuyItNowPrice,
            ReservePrice = data.ReservePrice,
            BestOfferEnabled = data.BestOfferEnabled,
            ShippingType = data.ShippingType,
            ShippingCost = data.ShippingCost,
            FreeShipping = data.FreeShipping,
            PickupLocation = data.PickupLocation,
            ShippingCostResponsible = data.ShippingCostResponsible,
            ReturnPolicy = data.ReturnPolicy,
            ReturnDays = data.ReturnDays,
            ShippingDetails = data.ShippingDetails,
            PrimaryImageUrl = data.PrimaryImageUrl,
            ExistingImages = data.Images
        });
    }

    // POST: /items/edit/{id}
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, EditItemViewModel model, IFormFileCollection? images)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
            return RedirectToAction("Login", "Auth");

        var dto = new UpdateItemDto
        {
            Title = model.Title,
            Description = model.Description,
            CategoryId = model.CategoryId,
            Condition = model.Condition,
            StartPrice = model.StartPrice,
            BuyItNowEnabled = model.BuyItNowEnabled,
            BuyItNowPrice = model.BuyItNowPrice,
            ReservePrice = model.ReservePrice,
            BestOfferEnabled = model.BestOfferEnabled,
            ShippingType = model.ShippingType,
            ShippingCost = model.ShippingCost,
            FreeShipping = model.FreeShipping,
            PickupLocation = model.PickupLocation,
            ShippingCostResponsible = model.ShippingCostResponsible,
            ReturnPolicy = model.ReturnPolicy,
            ReturnDays = model.ReturnDays,
            ShippingDetails = model.ShippingDetails,
            RemoveImageIds = model.RemoveImageIds,
            Images = images
        };

        var (success, error, data) = await _itemService.UpdateItemAsync(id, userId, dto);
        if (!success)
        {
            TempData["Error"] = error;
            ViewBag.Categories = await _itemService.GetAllCategoriesFlatAsync();
            ViewBag.ItemId = id;

            // Reload current images so the owner can retry
            var (_, _, current) = await _itemService.GetItemAsync(id);
            model.PrimaryImageUrl = current?.PrimaryImageUrl;
            model.ExistingImages = current?.Images ?? new();
            return View(model);
        }

        TempData["Success"] = _localizer["Msg_ItemUpdated"].Value;
        return RedirectToAction("Detail", new { id });
    }

    // POST: /items/delete/{id}
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
            return RedirectToAction("Login", "Auth");

        var (success, error) = await _itemService.DeleteItemAsync(id, userId);
        if (success)
            TempData["Success"] = _localizer["Msg_ListingDeleted"].Value;
        else
            TempData["Error"] = error;

        return RedirectToAction("MyItems", "Dashboard");
    }
}
