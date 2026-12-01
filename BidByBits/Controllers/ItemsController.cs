using BidByBits.Data.Models;
using BidByBits.Services.Items;
using Microsoft.AspNetCore.Mvc;

namespace BidByBits.Controllers;

public class ItemsController : Controller
{
    private readonly IItemService _itemService;

    public ItemsController(IItemService itemService)
    {
        _itemService = itemService;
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

        return View(data?.Items ?? new List<BidByBits.Models.Dtos.ItemSummaryDto>());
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
        return View(new BidByBits.Models.Dtos.CreateItemDto());
    }

    // POST: /items/create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BidByBits.Models.Dtos.CreateItemDto dto, IFormFileCollection? images)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr)) return RedirectToAction("Login", "Auth");
        var userId = int.Parse(userIdStr);

        dto.Images = images;

        var (success, error, data) = await _itemService.CreateItemAsync(userId, dto);
        if (!success)
        {
            TempData["Error"] = error;
            var categories = await _itemService.GetAllCategoriesFlatAsync();
            ViewBag.Categories = categories;
            return View(dto);
        }

        TempData["Success"] = "Item created successfully!";
        return RedirectToAction("Detail", new { id = data!.Id });
    }

    // GET: /items/edit/{id}
    public async Task<IActionResult> Edit(int id)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr)) return RedirectToAction("Login", "Auth");
        var userId = int.Parse(userIdStr);

        var (success, error, data) = await _itemService.GetItemAsync(id);
        if (!success || data is null)
            return NotFound();

        if (data.OwnerId != userId)
            return Forbid();

        if (data.Status == ItemStatus.Sold || data.Status == ItemStatus.Cancelled)
        {
            TempData["Error"] = "Cannot edit a sold or cancelled item.";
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
            ShippingDetails = data.ShippingDetails
        });
    }

    // POST: /items/edit/{id}
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, EditItemViewModel model)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr)) return RedirectToAction("Login", "Auth");
        var userId = int.Parse(userIdStr);

        var dto = new BidByBits.Models.Dtos.UpdateItemDto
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
            ShippingDetails = model.ShippingDetails
        };

        var (success, error, data) = await _itemService.UpdateItemAsync(id, userId, dto);
        if (!success)
        {
            TempData["Error"] = error;
            var categories = await _itemService.GetAllCategoriesFlatAsync();
            ViewBag.Categories = categories;
            return View(model);
        }

        TempData["Success"] = "Item updated successfully!";
        return RedirectToAction("Detail", new { id });
    }
}

public class EditItemViewModel
{
    public string? Title { get; set; }
    public string? Description { get; set; }
    public int? CategoryId { get; set; }
    public ItemCondition? Condition { get; set; }
    public decimal? StartPrice { get; set; }
    public bool? BuyItNowEnabled { get; set; }
    public decimal? BuyItNowPrice { get; set; }
    public decimal? ReservePrice { get; set; }
    public bool? BestOfferEnabled { get; set; }
    public ShippingType? ShippingType { get; set; }
    public decimal? ShippingCost { get; set; }
    public bool? FreeShipping { get; set; }
    public string? PickupLocation { get; set; }
    public CostResponsible? ShippingCostResponsible { get; set; }
    public ReturnPolicyType? ReturnPolicy { get; set; }
    public int? ReturnDays { get; set; }
    public string? ShippingDetails { get; set; }
}
