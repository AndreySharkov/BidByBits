using BidByBits.Data.Models.Dtos;

namespace BidByBits.Services.Orders;

public interface IOrderService
{
    Task<(bool success, string? error, OrderSummaryDto? order)> BuyNowAsync(int itemId, int buyerId, CheckoutRequestDto? checkout = null);
    /// <summary>Paged buyer order list; totalCount is the full row count (for pagination).</summary>
    Task<(bool success, string? error, List<OrderSummaryDto> orders, int totalCount)> GetBuyerOrdersAsync(int buyerId, int page = 1, int pageSize = 20);
    /// <summary>Paged seller order list; totalCount is the full row count (for pagination).</summary>
    Task<(bool success, string? error, List<OrderSummaryDto> orders, int totalCount)> GetSellerOrdersAsync(int sellerId, int page = 1, int pageSize = 20);
    Task<(bool success, string? error, OrderDetailDto? order)> GetOrderAsync(int orderId, int userId);
    Task<(bool success, string? error)> MarkShippedAsync(int orderId, int sellerId, string? trackingNo);
    Task<(bool success, string? error)> MarkDeliveredAsync(int orderId, int buyerId);
    /// <summary>Buyer confirms receipt of a delivered order: Delivered → Completed.</summary>
    Task<(bool success, string? error)> ConfirmReceiptAsync(int orderId, int buyerId);
    /// <summary>Cancels a pending order. actorIsSeller tells the caller which
    /// order list the acting user should land on afterwards (false on failure).</summary>
    Task<(bool success, string? error, bool actorIsSeller)> CancelOrderAsync(int orderId, int userId);
    Task<(bool success, string? error)> MarkPaidAsync(int orderId, int sellerId);
    Task<(bool success, string? error)> RefuseOrderAsync(int orderId, int buyerId, string? returnProofUrl);
    /// <summary>Loads a buyer's saved shipping profile (for checkout pre-fill).</summary>
    Task<(bool success, string? error, Data.Models.User? user)> GetBuyerProfileAsync(int buyerId);
    /// <summary>Finalizes expired auctions (marks Expired, creates winner orders). Returns the number of items finalized.</summary>
    Task<int> FinalizeExpiredAuctionsAsync();
}
