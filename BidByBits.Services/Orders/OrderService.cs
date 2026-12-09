using BidByBits.Data;
using BidByBits.Data.Models;
using BidByBits.Data.Models.Dtos;
using BidByBits.Data.Resources;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace BidByBits.Services.Orders;

public class OrderService : IOrderService
{
    private readonly ApplicationDbContext _context;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public OrderService(ApplicationDbContext context, IStringLocalizer<SharedResource> localizer)
    {
        _context = context;
        _localizer = localizer;
    }

    public async Task<(bool success, string? error, OrderSummaryDto? order)> BuyNowAsync(int itemId, int buyerId, CheckoutRequestDto? checkout = null)
    {
        try
        {
            var item = await _context.Items
                .Include(i => i.Owner)
                .FirstOrDefaultAsync(i => i.Id == itemId && i.Status == ItemStatus.Active);

            if (item == null)
                return (false, _localizer["Err_ItemNotAvailable"], null);

            if (item.OwnerId == buyerId)
                return (false, _localizer["Err_CannotBuyOwnItem"], null);

            if (!item.BuyItNowPrice.HasValue || item.BuyItNowPrice.Value <= 0)
                return (false, _localizer["Err_NotAvailableBuyNow"], null);

            var order = new Order
            {
                ItemId = item.Id,
                BuyerId = buyerId,
                SellerId = item.OwnerId,
                FinalPrice = item.BuyItNowPrice.Value,
                Status = OrderStatus.Pending,
                Paid = false,
                Shipped = false,
                CreatedAt = DateTime.UtcNow
            };

            // Shipping & payment details chosen at checkout
            if (checkout != null)
            {
                order.ShippingName = checkout.ShippingName?.Trim();
                order.ShippingPhone = checkout.ShippingPhone?.Trim();
                order.ShippingCity = checkout.ShippingCity?.Trim();
                order.ShippingAddress = checkout.ShippingAddress?.Trim();
                order.CourierPreference = checkout.CourierPreference;
                order.PaymentMethod = checkout.PaymentMethod;

                // Cash on delivery: courier collects payment, so mark as paid on delivery
                if (order.PaymentMethod == PaymentMethod.CashOnDelivery)
                    order.Paid = false;

                // Validate: courier shipments need contact details
                if (order.CourierPreference != CourierPreference.Pickup)
                {
                    if (string.IsNullOrWhiteSpace(order.ShippingPhone))
                        return (false, _localizer["Err_PhoneRequired"], null);
                    if (string.IsNullOrWhiteSpace(order.ShippingCity) || string.IsNullOrWhiteSpace(order.ShippingAddress))
                        return (false, _localizer["Err_CityAddressRequired"], null);
                }
            }

            _context.Orders.Add(order);
            await _context.SaveChangesAsync();

            // Update item status to Sold
            item.Status = ItemStatus.Sold;
            item.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            var summary = MapToSummary(order, order.Seller.DisplayName);
            return (true, null, summary);
        }
        catch (Exception ex)
        {
            return (false, _localizer["Err_FailedProcessPurchase", ex.Message], null);
        }
    }

    public async Task<(bool success, string? error, List<OrderSummaryDto> orders)> GetBuyerOrdersAsync(int buyerId, int page = 1, int pageSize = 20)
    {
        try
        {
            var orders = await _context.Orders
                .Where(o => o.BuyerId == buyerId)
                .Include(o => o.Item)
                .ThenInclude(i => i.Images)
                .Include(o => o.Seller)
                .OrderByDescending(o => o.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var result = orders.Select(o => MapToSummary(o, o.Seller.DisplayName)).ToList();
            return (true, null, result);
        }
        catch (Exception ex)
        {
            return (false, _localizer["Err_FailedFetchOrders", ex.Message], []);
        }
    }

    public async Task<(bool success, string? error, List<OrderSummaryDto> orders)> GetSellerOrdersAsync(int sellerId, int page = 1, int pageSize = 20)
    {
        try
        {
            var orders = await _context.Orders
                .Where(o => o.SellerId == sellerId)
                .Include(o => o.Item)
                .ThenInclude(i => i.Images)
                .Include(o => o.Buyer)
                .OrderByDescending(o => o.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var result = orders.Select(o => MapToSummary(o, o.Buyer.DisplayName)).ToList();
            return (true, null, result);
        }
        catch (Exception ex)
        {
            return (false, _localizer["Err_FailedFetchOrders", ex.Message], []);
        }
    }

    public async Task<(bool success, string? error, OrderDetailDto? order)> GetOrderAsync(int orderId, int userId)
    {
        try
        {
            var order = await _context.Orders
                .Include(o => o.Item)
                .ThenInclude(i => i.Images)
                .Include(o => o.Buyer)
                .Include(o => o.Seller)
                .FirstOrDefaultAsync(o => o.Id == orderId);

            if (order == null || (order.BuyerId != userId && order.SellerId != userId))
                return (false, _localizer["Err_OrderNotFoundDenied"], null);

            var itemImg = order.Item?.Images.FirstOrDefault();
            var imgUrl = !string.IsNullOrEmpty(itemImg?.FilePath) ? $"/uploads/items/{itemImg.FileName}" : null;
            var detail = new OrderDetailDto
            {
                Id = order.Id,
                ItemId = order.ItemId,
                ItemTitle = order.Item?.Title ?? "Unknown",
                ItemImageUrl = imgUrl,
                FinalPrice = order.FinalPrice,
                Status = order.Status,
                BuyerId = order.BuyerId,
                SellerId = order.SellerId,
                Paid = order.Paid,
                Shipped = order.Shipped,
                TrackingNo = order.TrackingNo,
                ShippingName = order.ShippingName,
                ShippingPhone = order.ShippingPhone,
                ShippingCity = order.ShippingCity,
                ShippingAddress = order.ShippingAddress,
                CourierPreference = order.CourierPreference,
                PaymentMethod = order.PaymentMethod,
                CreatedAt = order.CreatedAt,
                BuyerDisplayName = order.Buyer?.DisplayName ?? "Unknown",
                SellerDisplayName = order.Seller?.DisplayName ?? "Unknown"
            };

            return (true, null, detail);
        }
        catch (Exception ex)
        {
            return (false, _localizer["Err_FailedFetchOrder", ex.Message], null);
        }
    }

    public async Task<(bool success, string? error)> MarkShippedAsync(int orderId, int sellerId, string? trackingNo)
    {
        try
        {
            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == orderId && o.SellerId == sellerId);
            if (order == null)
                return (false, _localizer["Err_OrderNotFound"]);

            order.Shipped = true;
            order.TrackingNo = trackingNo;
            order.Status = OrderStatus.Shipped;
            await _context.SaveChangesAsync();

            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, _localizer["Err_FailedUpdateShipment", ex.Message]);
        }
    }

    public async Task<(bool success, string? error)> MarkDeliveredAsync(int orderId, int buyerId)
    {
        try
        {
            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == orderId && o.BuyerId == buyerId);
            if (order == null)
                return (false, _localizer["Err_OrderNotFound"]);

            if (order.Status != OrderStatus.Shipped)
                return (false, _localizer["Err_OnlyShippedDeliverable"]);

            order.Status = OrderStatus.Delivered;
            order.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, _localizer["Err_FailedMarkDelivered", ex.Message]);
        }
    }

    public async Task<(bool success, string? error)> CancelOrderAsync(int orderId, int userId)
    {
        try
        {
            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == orderId);
            if (order == null)
                return (false, _localizer["Err_OrderNotFound"]);

            if (order.BuyerId != userId && order.SellerId != userId)
                return (false, _localizer["Err_AccessDenied"]);

            if (order.Status == OrderStatus.Cancelled || order.Status == OrderStatus.Refunded)
                return (false, _localizer["Err_OrderAlreadyFinal"]);

            if (order.Shipped)
                return (false, _localizer["Err_CannotCancelShipped"]);

            order.Status = OrderStatus.Cancelled;
            await _context.SaveChangesAsync();

            // Restore item to Active status
            var item = await _context.Items.FirstOrDefaultAsync(i => i.Id == order.ItemId);
            if (item != null && item.Status == ItemStatus.Sold)
            {
                item.Status = ItemStatus.Active;
                await _context.SaveChangesAsync();
            }

            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, _localizer["Err_FailedCancelOrder", ex.Message]);
        }
    }

    public async Task<(bool success, string? error)> MarkPaidAsync(int orderId, int sellerId)
    {
        try
        {
            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == orderId && o.SellerId == sellerId);
            if (order == null)
                return (false, _localizer["Err_OrderNotFound"]);

            if (order.Status == OrderStatus.Cancelled || order.Status == OrderStatus.Refunded)
                return (false, _localizer["Err_CannotMarkPaidFinal"]);

            order.Paid = true;
            order.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, _localizer["Err_FailedMarkPaid", ex.Message]);
        }
    }

    public async Task<(bool success, string? error)> RefuseOrderAsync(int orderId, int buyerId, string? returnProofUrl)
    {
        try
        {
            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == orderId && o.BuyerId == buyerId);
            if (order == null)
                return (false, _localizer["Err_OrderNotFound"]);

            if (order.Status != OrderStatus.Delivered && order.Status != OrderStatus.Completed)
                return (false, _localizer["Err_OnlyRefuseDelivered"]);

            order.Refused = true;
            order.ReturnProofUrl = returnProofUrl;
            order.Status = OrderStatus.Refunded;
            order.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            // Restore item to Active status
            var item = await _context.Items.FirstOrDefaultAsync(i => i.Id == order.ItemId);
            if (item != null && item.Status == ItemStatus.Sold)
            {
                item.Status = ItemStatus.Active;
                await _context.SaveChangesAsync();
            }

            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, _localizer["Err_FailedRefuseOrder", ex.Message]);
        }
    }

    private OrderSummaryDto MapToSummary(Order order, string otherDisplayName)
    {
        var itemImg = order.Item?.Images.FirstOrDefault();
        var imgUrl = !string.IsNullOrEmpty(itemImg?.FilePath) ? $"/uploads/items/{itemImg.FileName}" : null;
        return new OrderSummaryDto
        {
            Id = order.Id,
            ItemId = order.ItemId,
            ItemTitle = order.Item?.Title ?? "Unknown",
            ItemImageUrl = imgUrl,
            FinalPrice = order.FinalPrice,
            Status = order.Status,
            CreatedAt = order.CreatedAt,
            BuyerDisplayName = order.Buyer?.DisplayName ?? "Unknown",
            SellerDisplayName = otherDisplayName
        };
    }
}
