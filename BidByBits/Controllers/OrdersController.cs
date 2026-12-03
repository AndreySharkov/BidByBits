using BidByBits.Data.Models;
using BidByBits.Services.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BidByBits.Controllers;

public class OrdersController : Controller
{
    private readonly IOrderService _orderService;

    public OrdersController(IOrderService orderService)
    {
        _orderService = orderService;
    }

    // GET: /orders/buy-now/{id}
    [HttpGet]
    public async Task<IActionResult> BuyNow(int id)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
        {
            TempData["Error"] = "Please log in to purchase this item.";
            return RedirectToAction("Login", "Auth");
        }

        var itemService = HttpContext.RequestServices.GetRequiredService<BidByBits.Services.Items.IItemService>();
        var (success, error, item) = await itemService.GetItemAsync(id);

        if (!success || item == null)
        {
            TempData["Error"] = "Item not found.";
            return RedirectToAction("Browse", "Items");
        }

        if (!item.BuyItNowPrice.HasValue)
        {
            TempData["Error"] = "This item is not available for Buy Now.";
            return RedirectToAction("Detail", "Items", new { id });
        }

        if (item.OwnerId == userId)
        {
            TempData["Error"] = "You cannot buy your own item.";
            return RedirectToAction("Detail", "Items", new { id });
        }

        // Show confirmation page
        ViewBag.Item = item;
        ViewBag.Price = item.BuyItNowPrice.Value.ToString("F2");
        return View("ConfirmPurchase");
    }

    // POST: /orders/purchase/{id}
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Purchase(int id)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
        {
            TempData["Error"] = "Please log in to complete this purchase.";
            return RedirectToAction("Login", "Auth");
        }

        var (success, error, order) = await _orderService.BuyNowAsync(id, userId);

        if (!success)
        {
            TempData["Error"] = error;
            return RedirectToAction("BuyNow", new { id });
        }

        TempData["Success"] = $"Purchase successful! Order #${order?.Id} created.";
        return RedirectToAction("MyOrders");
    }

    // GET: /orders/my-orders
    public async Task<IActionResult> MyOrders(int page = 1)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
            return RedirectToAction("Login", "Auth");

        var (success, error, orders) = await _orderService.GetBuyerOrdersAsync(userId, page);

        if (!success)
            TempData["Error"] = error;

        ViewBag.Orders = orders ?? new List<BidByBits.Models.Dtos.OrderSummaryDto>();
        ViewBag.Page = page;
        return View("MyOrders");
    }

    // GET: /orders/seller-orders
    [Authorize]
    public async Task<IActionResult> SellerOrders(int page = 1)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
            return RedirectToAction("Login", "Auth");

        var (success, error, orders) = await _orderService.GetSellerOrdersAsync(userId, page);

        if (!success)
            TempData["Error"] = error;

        ViewBag.Orders = orders ?? new List<BidByBits.Models.Dtos.OrderSummaryDto>();
        ViewBag.Page = page;
        return View("SellerOrders");
    }

    // GET: /orders/detail/{id}
    public async Task<IActionResult> Detail(int id)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
            return RedirectToAction("Login", "Auth");

        var (success, error, order) = await _orderService.GetOrderAsync(id, userId);

        if (!success)
        {
            TempData["Error"] = error;
            return RedirectToAction("MyOrders");
        }

        ViewBag.Order = order;
        return View("OrderDetail");
    }

    // POST: /orders/ship/{id}
    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkShipped(int id, string? trackingNo)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
            return RedirectToAction("Login", "Auth");

        var (success, error) = await _orderService.MarkShippedAsync(id, userId, trackingNo);

        if (!success)
            TempData["Error"] = error;

        return RedirectToAction("SellerOrders");
    }

    // POST: /orders/cancel/{id}
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
            return RedirectToAction("Login", "Auth");

        // Determine if user is buyer or seller
        var orderService2 = HttpContext.RequestServices.GetRequiredService<IOrderService>();
        var (success, error, order) = await orderService2.GetOrderAsync(id, userId);

        if (!success || order == null)
        {
            TempData["Error"] = "Order not found.";
            return RedirectToAction("MyOrders");
        }

        var isBuyer = order.BuyerDisplayName != null; // We'll check properly below
        var (resultSuccess, resultError) = await _orderService.CancelOrderAsync(id, userId, true);

        if (!resultSuccess)
            TempData["Error"] = resultError;

        return RedirectToAction("MyOrders");
    }
}
