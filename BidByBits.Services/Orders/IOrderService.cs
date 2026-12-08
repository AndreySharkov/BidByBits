using BidByBits.Data.Models.Dtos;

namespace BidByBits.Services.Orders;

public interface IOrderService
{
    Task<(bool success, string? error, OrderSummaryDto? order)> BuyNowAsync(int itemId, int buyerId, CheckoutRequestDto? checkout = null);
    Task<(bool success, string? error, List<OrderSummaryDto> orders)> GetBuyerOrdersAsync(int buyerId, int page = 1, int pageSize = 20);
    Task<(bool success, string? error, List<OrderSummaryDto> orders)> GetSellerOrdersAsync(int sellerId, int page = 1, int pageSize = 20);
    Task<(bool success, string? error, OrderDetailDto? order)> GetOrderAsync(int orderId, int userId);
    Task<(bool success, string? error)> MarkShippedAsync(int orderId, int sellerId, string? trackingNo);
    Task<(bool success, string? error)> MarkDeliveredAsync(int orderId, int buyerId);
    Task<(bool success, string? error)> CancelOrderAsync(int orderId, int userId);
    Task<(bool success, string? error)> MarkPaidAsync(int orderId, int sellerId);
    Task<(bool success, string? error)> RefuseOrderAsync(int orderId, int buyerId, string? returnProofUrl);
}
