using BidByBits.Services.Orders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BidByBits.Services.Seeding;

/// <summary>
/// Background service that periodically finalizes expired auctions: marks them
/// Expired and creates an order for the highest bidder (when the reserve was
/// met) so the sale can be tracked through the normal order flow.
/// </summary>
public class AuctionFinalizerService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AuctionFinalizerService> _logger;
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    public AuctionFinalizerService(IServiceScopeFactory scopeFactory, ILogger<AuctionFinalizerService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var orderService = scope.ServiceProvider.GetRequiredService<IOrderService>();
                var finalized = await orderService.FinalizeExpiredAuctionsAsync();
                if (finalized > 0)
                    _logger.LogInformation("Auction finalizer: finalized {Count} expired auction(s)", finalized);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Auction finalizer failed");
            }

            try
            {
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
