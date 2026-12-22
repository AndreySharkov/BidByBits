using BidByBits.Data;
using BidByBits.Data.Models;
using BidByBits.Data.Models.Dtos;
using BidByBits.Data.Resources;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Localization;

namespace BidByBits.Services.Orders;

public class OrderService : IOrderService
{
    private readonly ApplicationDbContext _context;
    private readonly IStringLocalizer<SharedResource> _localizer;
    private readonly ILogger<OrderService> _logger;

    public OrderService(ApplicationDbContext context, IStringLocalizer<SharedResource> localizer, ILogger<OrderService> logger)
    {
        _context = context;
        _localizer = localizer;
        _logger = logger;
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

            // Resolve the purchase price:
            // - an enabled Buy-It-Now price wins when it is set and positive;
            // - otherwise a FixedPrice listing is bought directly at its
            //   listed StartPrice (the item detail page offers Buy-It-Now for
            //   those items too, so the purchase must succeed at that price).
            decimal purchasePrice;
            if (item.BuyItNowEnabled && item.BuyItNowPrice.HasValue && item.BuyItNowPrice.Value > 0)
                purchasePrice = item.BuyItNowPrice.Value;
            else if (item.Type == ItemType.FixedPrice && item.StartPrice > 0)
                purchasePrice = item.StartPrice;
            else
                return (false, _localizer["Err_NotAvailableBuyNow"], null);

            // Shipping is only charged to the buyer when the listing is not
            // free-shipping and the buyer is the responsible party. It is
            // part of the order total so the recorded price matches the
            // total shown on the checkout confirmation page.
            var shippingAmount = (!item.FreeShipping && item.ShippingCostResponsible == CostResponsible.Buyer)
                ? Math.Max(0, item.ShippingCost)
                : 0m;
            var totalPrice = purchasePrice + shippingAmount;

            // Validate checkout details BEFORE touching the database
            string? shippingName = null, shippingPhone = null, shippingCity = null, shippingAddress = null;
            CourierPreference courier = CourierPreference.Pickup;
            PaymentMethod payment = PaymentMethod.Prepaid;

            if (checkout != null)
            {
                shippingName = checkout.ShippingName?.Trim();
                shippingPhone = checkout.ShippingPhone?.Trim();
                shippingCity = checkout.ShippingCity?.Trim();
                shippingAddress = checkout.ShippingAddress?.Trim();
                courier = checkout.CourierPreference;
                payment = checkout.PaymentMethod;

                // Courier shipments need contact details
                if (courier != CourierPreference.Pickup)
                {
                    if (string.IsNullOrWhiteSpace(shippingPhone))
                        return (false, _localizer["Err_PhoneRequired"], null);
                    if (string.IsNullOrWhiteSpace(shippingCity) || string.IsNullOrWhiteSpace(shippingAddress))
                        return (false, _localizer["Err_CityAddressRequired"], null);
                }
            }

            var order = new Order
            {
                ItemId = item.Id,
                BuyerId = buyerId,
                SellerId = item.OwnerId,
                FinalPrice = totalPrice,
                Status = OrderStatus.Pending,
                Paid = false,
                Shipped = false,
                CreatedAt = DateTime.UtcNow,
                ShippingName = shippingName,
                ShippingPhone = shippingPhone,
                ShippingCity = shippingCity,
                ShippingAddress = shippingAddress,
                CourierPreference = courier,
                PaymentMethod = payment
            };

            // Transaction: create the order and flip the item to Sold atomically.
            // The guarded item UPDATE is the concurrency gate — a second
            // concurrent Buy-It-Now finds the item no longer Active and fails.
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                _context.Orders.Add(order);
                await _context.SaveChangesAsync();

                var rows = await _context.Items
                    .Where(i => i.Id == itemId && i.Status == ItemStatus.Active)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(i => i.Status, ItemStatus.Sold)
                        .SetProperty(i => i.UpdatedAt, DateTime.UtcNow));

                if (rows == 0)
                {
                    // Someone else bought it first — roll back our order.
                    await transaction.RollbackAsync();
                    return (false, _localizer["Err_ItemNotAvailable"], null);
                }

                await transaction.CommitAsync();
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }

            var summary = MapToSummary(order, order.Seller.DisplayName);
            return (true, null, summary);
        }
        catch (Exception ex)
        {
            // Log the real exception; never leak ex.Message to the UI.
            _logger.LogError(ex, "BuyNow failed for item {ItemId}, buyer {BuyerId}", itemId, buyerId);
            return (false, _localizer["Err_FailedProcessPurchase"], null);
        }
    }

    public async Task<(bool success, string? error, List<OrderSummaryDto> orders, int totalCount)> GetBuyerOrdersAsync(int buyerId, int page = 1, int pageSize = 20)
    {
        try
        {
            if (page < 1) page = 1;
            var query = _context.Orders.Where(o => o.BuyerId == buyerId);
            var totalCount = await query.CountAsync();

            var orders = await query
                .Include(o => o.Item)
                .ThenInclude(i => i.Images)
                .Include(o => o.Seller)
                .OrderByDescending(o => o.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var result = orders.Select(o => MapToSummary(o, o.Seller.DisplayName)).ToList();
            return (true, null, result, totalCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to fetch buyer orders for user {BuyerId}", buyerId);
            return (false, _localizer["Err_FailedFetchOrders"], [], 0);
        }
    }

    public async Task<(bool success, string? error, List<OrderSummaryDto> orders, int totalCount)> GetSellerOrdersAsync(int sellerId, int page = 1, int pageSize = 20)
    {
        try
        {
            if (page < 1) page = 1;
            var query = _context.Orders.Where(o => o.SellerId == sellerId);
            var totalCount = await query.CountAsync();

            var orders = await query
                .Include(o => o.Item)
                .ThenInclude(i => i.Images)
                .Include(o => o.Buyer)
                .OrderByDescending(o => o.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var result = orders.Select(o => MapToSummary(o, o.Buyer.DisplayName)).ToList();
            return (true, null, result, totalCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to fetch seller orders for user {SellerId}", sellerId);
            return (false, _localizer["Err_FailedFetchOrders"], [], 0);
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

            var detail = MapToDetail(order);
            return (true, null, detail);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to fetch order {OrderId}", orderId);
            return (false, _localizer["Err_FailedFetchOrder"], null);
        }
    }

    public async Task<(bool success, string? error)> MarkShippedAsync(int orderId, int sellerId, string? trackingNo)
    {
        try
        {
            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == orderId && o.SellerId == sellerId);
            if (order == null)
                return (false, _localizer["Err_OrderNotFound"]);

            if (order.Status is OrderStatus.Cancelled or OrderStatus.Refunded)
                return (false, _localizer["Err_OrderAlreadyFinal"]);

            order.Shipped = true;
            order.TrackingNo = trackingNo;
            order.Status = OrderStatus.Shipped;
            order.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            return (true, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to mark order {OrderId} shipped", orderId);
            return (false, _localizer["Err_FailedUpdateShipment"]);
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
            _logger.LogError(ex, "Failed to mark order {OrderId} delivered", orderId);
            return (false, _localizer["Err_FailedMarkDelivered"]);
        }
    }

    public async Task<(bool success, string? error)> ConfirmReceiptAsync(int orderId, int buyerId)
    {
        try
        {
            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == orderId && o.BuyerId == buyerId);
            if (order == null)
                return (false, _localizer["Err_OrderNotFound"]);

            // Only a delivered order can be completed — this is the buyer's
            // positive closure of the flow (Pending → Shipped → Delivered →
            // Completed). Refusal of a delivered/completed order remains the
            // alternative path and is handled by RefuseOrderAsync.
            if (order.Status != OrderStatus.Delivered)
                return (false, _localizer["Err_OnlyDeliveredCompletable"]);

            order.Status = OrderStatus.Completed;
            order.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            return (true, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to confirm receipt for order {OrderId}", orderId);
            return (false, _localizer["Err_FailedCompleteOrder"]);
        }
    }

    public async Task<(bool success, string? error, bool actorIsSeller)> CancelOrderAsync(int orderId, int userId)
    {
        try
        {
            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == orderId);
            if (order == null)
                return (false, _localizer["Err_OrderNotFound"], false);

            if (order.BuyerId != userId && order.SellerId != userId)
                return (false, _localizer["Err_AccessDenied"], false);

            if (order.Status == OrderStatus.Cancelled || order.Status == OrderStatus.Refunded)
                return (false, _localizer["Err_OrderAlreadyFinal"], false);

            if (order.Shipped)
                return (false, _localizer["Err_CannotCancelShipped"], false);

            // Sellers may not dodge auction wins. The finalizer flips an
            // expired auction's item to Expired in the same transaction
            // that creates the winner's order, so "item is Expired" <=>
            // "this is an auction-win order" — exactly the case a seller
            // must not back out of. (A Buy-It-Now on a bid-containing
            // auction would have left the item Sold, and the seller keeps
            // cancel rights on those direct sales.)
            if (order.SellerId == userId && order.BuyerId != userId
                && await _context.Items.AnyAsync(i => i.Id == order.ItemId && i.Status == ItemStatus.Expired))
                return (false, _localizer["Err_SellerCannotCancelAuctionOrder"], false);

            // Transaction: cancel the order and restore the item together,
            // so a failure can never leave the item stuck as Sold.
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                order.Status = OrderStatus.Cancelled;
                order.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                var item = await _context.Items.FirstOrDefaultAsync(i => i.Id == order.ItemId);
                if (item != null && item.Status == ItemStatus.Sold)
                {
                    // An expired auction's item is NOT Sold, so it stays
                    // Expired after a buyer cancel — the auction is over;
                    // relisting means creating a new listing.
                    item.Status = ItemStatus.Active;
                    item.UpdatedAt = DateTime.UtcNow;
                    await _context.SaveChangesAsync();
                }

                await transaction.CommitAsync();
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }

            return (true, null, order.SellerId == userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to cancel order {OrderId}", orderId);
            return (false, _localizer["Err_FailedCancelOrder"], false);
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
            _logger.LogError(ex, "Failed to mark order {OrderId} paid", orderId);
            return (false, _localizer["Err_FailedMarkPaid"]);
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

            // Transaction: refuse the order, log the credibility event and
            // restore the item atomically.
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                order.Refused = true;
                order.ReturnProofUrl = returnProofUrl;
                order.Status = OrderStatus.Refunded;
                order.UpdatedAt = DateTime.UtcNow;

                // Credibility log: this is what the refusal-logging feature is for.
                _context.CredibilityLogs.Add(new CredibilityLog
                {
                    OrderId = order.Id,
                    UserId = order.BuyerId,
                    Refused = true,
                    ProofGiven = !string.IsNullOrEmpty(returnProofUrl),
                    Resolved = false,
                    CreatedAt = DateTime.UtcNow
                });

                await _context.SaveChangesAsync();

                var item = await _context.Items.FirstOrDefaultAsync(i => i.Id == order.ItemId);
                if (item != null && item.Status == ItemStatus.Sold)
                {
                    item.Status = ItemStatus.Active;
                    item.UpdatedAt = DateTime.UtcNow;
                    await _context.SaveChangesAsync();
                }

                await transaction.CommitAsync();
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }

            return (true, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to refuse order {OrderId}", orderId);
            return (false, _localizer["Err_FailedRefuseOrder"]);
        }
    }

    public async Task<(bool success, string? error, Data.Models.User? user)> GetBuyerProfileAsync(int buyerId)
    {
        try
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == buyerId && u.IsActive);
            return (user != null, null, user);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load profile for user {BuyerId}", buyerId);
            return (false, _localizer["Err_FailedFetchOrder"], null);
        }
    }

    /// <summary>
    /// Finalizes expired auctions: marks them Expired and, when the reserve was
    /// met, creates an order for the highest bidder so the sale can be tracked
    /// through the normal order flow. Idempotent — safe to call repeatedly.
    /// </summary>
    public async Task<int> FinalizeExpiredAuctionsAsync()
    {
        var now = DateTime.UtcNow;
        var expired = await _context.Items
            .Include(i => i.Bids)
            .Where(i => i.Type == ItemType.Auction
                        && i.Status == ItemStatus.Active
                        && i.AuctionEnd.HasValue
                        && i.AuctionEnd.Value <= now)
            .ToListAsync();

        var finalized = 0;
        foreach (var item in expired)
        {
            // One transaction per item so a failure on one expired auction
            // never blocks the rest of the batch.
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var highest = item.Bids.OrderByDescending(b => b.Amount).FirstOrDefault();
                var reserveMet = !item.ReservePrice.HasValue || item.ReserveMet;

                // Guarded flip: only expire the item while it is still Active,
                // using the same concurrency gate as BuyNowAsync/PlaceBidAsync.
                // A concurrent Buy-It-Now (Active -> Sold) therefore wins the
                // race and is never overwritten, and a winner order is only
                // created when this run actually closed the item.
                var rows = await _context.Items
                    .Where(i => i.Id == item.Id && i.Status == ItemStatus.Active)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(i => i.Status, ItemStatus.Expired)
                        .SetProperty(i => i.UpdatedAt, now));

                if (rows == 0)
                {
                    // Someone else closed this item first (e.g. Buy-It-Now) —
                    // leave it alone.
                    await transaction.RollbackAsync();
                    continue;
                }

                if (highest != null && reserveMet)
                {
                    // Don't create a second order if one already exists for this item
                    var existing = await _context.Orders.AnyAsync(o => o.ItemId == item.Id);
                    if (!existing)
                    {
                        _context.Orders.Add(new Order
                        {
                            ItemId = item.Id,
                            BuyerId = highest.UserId,
                            SellerId = item.OwnerId,
                            FinalPrice = highest.Amount,
                            Status = OrderStatus.Pending,
                            Paid = false,
                            Shipped = false,
                            CreatedAt = now
                        });
                    }
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                finalized++;
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "Failed to finalize auction item {ItemId}", item.Id);
            }
        }

        return finalized;
    }

    private OrderDetailDto MapToDetail(Order order)
    {
        var imgUrl = GetPrimaryImageUrl(order.Item);
        return new OrderDetailDto
        {
            Id = order.Id,
            ItemId = order.ItemId,
            ItemTitle = order.Item?.Title ?? _localizer["Msg_UnknownItem"].Value,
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
            BuyerDisplayName = order.Buyer?.DisplayName ?? _localizer["Msg_UnknownUser"].Value,
            SellerDisplayName = order.Seller?.DisplayName ?? _localizer["Msg_UnknownUser"].Value
        };
    }

    private OrderSummaryDto MapToSummary(Order order, string otherDisplayName)
    {
        return new OrderSummaryDto
        {
            Id = order.Id,
            ItemId = order.ItemId,
            ItemTitle = order.Item?.Title ?? _localizer["Msg_UnknownItem"].Value,
            ItemImageUrl = GetPrimaryImageUrl(order.Item),
            FinalPrice = order.FinalPrice,
            Status = order.Status,
            CreatedAt = order.CreatedAt,
            BuyerDisplayName = order.Buyer?.DisplayName ?? _localizer["Msg_UnknownUser"].Value,
            SellerDisplayName = otherDisplayName
        };
    }

    /// <summary>
    /// Builds the public URL of an item's primary image. Images are stored under
    /// wwwroot/uploads/items/{itemId}/{file}, so the URL must be derived from
    /// the stored FilePath (not the original FileName, which is never served).
    /// </summary>
    private static string? GetPrimaryImageUrl(Item? item)
    {
        if (item == null) return null;

        var img = item.Images
            .OrderBy(i => i.DisplayOrder)
            .ThenBy(i => i.Id)
            .FirstOrDefault();

        return !string.IsNullOrEmpty(img?.FilePath) ? img.FilePath : null;
    }
}
