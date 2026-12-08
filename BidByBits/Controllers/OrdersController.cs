using BidByBits.Data.Models;
using BidByBits.Data.Models.Dtos;
using BidByBits.Services.Items;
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

        var itemService = HttpContext.RequestServices.GetRequiredService<IItemService>();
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

        // Show confirmation page, pre-filled with the buyer's saved shipping address
        var user = await HttpContext.RequestServices
            .GetRequiredService<BidByBits.Data.ApplicationDbContext>()
            .Users.FindAsync(userId);

        ViewBag.Item = item;
        ViewBag.Price = item.BuyItNowPrice.Value.ToString("F2");
        ViewBag.SavedShippingName = user?.ShippingName;
        ViewBag.SavedShippingPhone = user?.ShippingPhone;
        ViewBag.SavedShippingCity = user?.ShippingCity;
        ViewBag.SavedShippingAddress = user?.ShippingAddress;
        return View("ConfirmPurchase");
    }

    // POST: /orders/purchase/{id}
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Purchase(int id, CheckoutRequestDto checkout)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
        {
            TempData["Error"] = "Please log in to complete this purchase.";
            return RedirectToAction("Login", "Auth");
        }

        var (success, error, order) = await _orderService.BuyNowAsync(id, userId, checkout);

        if (!success)
        {
            TempData["Error"] = error;
            return RedirectToAction("BuyNow", new { id });
        }

        TempData["Success"] = $"Purchase successful! Order #{order?.Id} created.";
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

        ViewBag.Orders = orders ?? new List<OrderSummaryDto>();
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

        ViewBag.Orders = orders ?? new List<OrderSummaryDto>();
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

        var (success, error) = await _orderService.CancelOrderAsync(id, userId);

        if (!success)
            TempData["Error"] = error;
        else
            TempData["Success"] = "Order cancelled.";

        return RedirectToAction("MyOrders");
    }

    // POST: /orders/mark-delivered/{id}
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkDelivered(int id)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
            return RedirectToAction("Login", "Auth");

        var (success, error) = await _orderService.MarkDeliveredAsync(id, userId);

        if (!success)
            TempData["Error"] = error;
        else
            TempData["Success"] = "Order marked as delivered. You can now refuse it if there is a problem.";

        return RedirectToAction("Detail", new { id });
    }

    // POST: /Orders/MarkPaid/{id}
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkPaid(int id)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
            return RedirectToAction("Login", "Auth");

        var (success, error) = await _orderService.MarkPaidAsync(id, userId);

        if (!success)
            TempData["Error"] = error;
        else
            TempData["Success"] = "Order marked as paid.";

        return RedirectToAction("Detail", new { id });
    }

    // GET: /orders/refuse/{id}
    [HttpGet]
    public async Task<IActionResult> Refuse(int id)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
            return RedirectToAction("Login", "Auth");

        var (success, error, order) = await _orderService.GetOrderAsync(id, userId);

        if (!success || order == null)
        {
            TempData["Error"] = "Order not found.";
            return RedirectToAction("MyOrders");
        }

        if (order.BuyerId != userId)
        {
            TempData["Error"] = "Only the buyer can refuse an order.";
            return RedirectToAction("Detail", new { id });
        }

        if (order.Status != OrderStatus.Delivered && order.Status != OrderStatus.Completed)
        {
            TempData["Error"] = "Can only refuse delivered orders.";
            return RedirectToAction("Detail", new { id });
        }

        ViewBag.Order = order;
        return View("RefuseOrder");
    }

    // POST: /orders/refuse/{id}
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Refuse(int id, IFormFile? returnProof)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
            return RedirectToAction("Login", "Auth");

        string? proofUrl = null;
        if (returnProof != null && returnProof.Length > 0)
        {
            var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
            var ext = Path.GetExtension(returnProof.FileName).ToLowerInvariant();
            if (!allowedExtensions.Contains(ext))
            {
                TempData["Error"] = "Return proof must be an image (jpg, png, webp or gif).";
                return RedirectToAction("Refuse", new { id });
            }

            var uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "returns");
            Directory.CreateDirectory(uploadsFolder);
            var fileName = $"{userId}_{id}_{Guid.NewGuid()}{Path.GetExtension(returnProof.FileName)}";
            var filePath = Path.Combine(uploadsFolder, fileName);
            await using var fileStream = new FileStream(filePath, FileMode.Create);
            await returnProof.CopyToAsync(fileStream);
            proofUrl = $"/uploads/returns/{fileName}";
        }

        var (success, error) = await _orderService.RefuseOrderAsync(id, userId, proofUrl);

        if (!success)
            TempData["Error"] = error;
        else
            TempData["Success"] = "Order refused. Return proof has been recorded.";

        return RedirectToAction("MyOrders");
    }
}
