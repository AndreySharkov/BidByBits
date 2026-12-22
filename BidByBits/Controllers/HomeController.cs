using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using BidByBits.Models;
using BidByBits.Services.Items;

namespace BidByBits.Controllers;

public class HomeController : Controller
{
    private readonly IItemService _itemService;

    public HomeController(IItemService itemService)
    {
        _itemService = itemService;
    }

    public async Task<IActionResult> Index()
    {
        var result = await _itemService.SearchItemsAsync(
            query: null, categoryId: null, type: null, condition: null,
            minPrice: null, maxPrice: null, bestOffer: null, sortBy: "newest",
            page: 1, pageSize: 8);

        if (result.Success)
        {
            ViewBag.LatestItems = result.Data.Items;
        }

        // Hero highlights come from dedicated catalogue-wide queries — not
        // from the newest-8 grid above.
        var highlights = await _itemService.GetHomeHighlightsAsync();
        ViewBag.LiveLot = highlights.LiveLot;
        ViewBag.ActiveAuctionCount = highlights.ActiveAuctionCount;

        ViewBag.Categories = await _itemService.GetCategoryTreeAsync();
        // Flat list with full display paths — powers the category picker
        // that sits next to the hero search bar.
        ViewBag.CategoryOptions = await _itemService.GetAllCategoriesFlatAsync();

        return View();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    public IActionResult Help()
    {
        return View();
    }

    public IActionResult Terms()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
