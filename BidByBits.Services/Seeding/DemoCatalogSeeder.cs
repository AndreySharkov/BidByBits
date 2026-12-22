using BidByBits.Data;
using BidByBits.Data.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BidByBits.Services.Seeding;

/// <summary>
/// Development-only demo catalog for the "final look": a handful of realistic
/// listings with real product photographs. Idempotent — keyed on a known
/// listing title, so it never duplicates and never touches user-created rows.
/// Photographs are downloaded once and cached under wwwroot/uploads/seed
/// (offline-safe on later runs); a failed download is skipped so the app
/// still starts without network access.
/// </summary>
public static class DemoCatalogSeeder
{

    private sealed record SeedItem(
        string Slug, string Title, string Description, int CategoryId,
        ItemType Type, ItemCondition Condition, decimal StartPrice,
        decimal? BuyItNowPrice, decimal CurrentHighestBid, int BidCount,
        int EndsInHours, decimal ShippingCost, bool FreeShipping,
        bool ReserveMet);

    public static async Task SeedDemoCatalogAsync(ApplicationDbContext db, string webRootPath, ILogger? logger = null)
    {
        // Idempotency: skip if any of our known listings already exists. We key
        // on titles (not a marker in the description) because the description
        // is user-visible copy.
        if (db.Items.Any(i => i.Title == "Sony α6000 Mirrorless Kit — 16–50mm")) return;
        if (!db.Users.Any()) return;

        var sellerId = await db.Users.OrderBy(u => u.Id).Select(u => u.Id).FirstAsync();
        var bidderIds = await db.Users.OrderBy(u => u.Id).Skip(1).Take(3).Select(u => u.Id).ToListAsync();
        if (bidderIds.Count == 0) bidderIds = new List<int> { sellerId };

        var now = DateTime.UtcNow;
        var seedDir = Path.Combine(webRootPath, "uploads", "seed");
        Directory.CreateDirectory(seedDir);

        // Declared in CreationOrder; each has a real royalty-free product photo
        // (Unsplash CDN), downloaded once into wwwroot/uploads/seed/<slug>.jpg.
        var seed = new (SeedItem Item, string PhotoId)[]
        {
            (new SeedItem("camera", "Sony α6000 Mirrorless Kit — 16–50mm", "Complete mirrorless starter kit with the 16–50mm power zoom, two batteries, charger and original strap. Shutter count under 4,200. Body and lens are clean, no scratches or fungus — see photos.", 2, ItemType.Auction, ItemCondition.Used, 420m, 690m, 545m, 7, 52, 18m, false, false), "photo-1516035069371-29a1b244cc32"),
            (new SeedItem("headphones", "Beyerdynamic DT 990 Pro Studio Headphones", "Open-back 250 Ω reference headphones, velour earpads fresh, cable uncoiled with no kinks. Ideal for mixing; comes in the original box with the 6.3 mm adapter.", 6, ItemType.Auction, ItemCondition.Used, 95m, null, 130m, 5, 9, 9.5m, false, true), "photo-1505740420928-5e560c06d30e"),
            (new SeedItem("watch", "Seiko 5 Sports Automatic — Steel Bracelet", "Automatic 4R36 movement, 100 m water resistance, day-date. Light desk-diving marks on the clasp, sapphire crystal flawless. Sized for a 17 cm wrist, two spare links included.", 17, ItemType.FixedPrice, ItemCondition.Refurbished, 189m, 189m, 0m, 0, 120, 0m, true, false), "photo-1523275335684-37898b6baf30"),
            (new SeedItem("keyboard", "Keychron K2 Mechanical Keyboard — Hot-Swap", "75% wireless mechanical keyboard, RGB backlight, hot-swappable Gateron reds. Pre-lubed stabs, PBT keycaps in good shape. Bluetooth + USB-C, included cable.", 4, ItemType.FixedPrice, ItemCondition.Used, 64m, 64m, 0m, 0, 96, 7.9m, false, false), "photo-1587829741301-dc798b83add3"),
            (new SeedItem("coffee", "Comandante C40 Hand Grinder — Walnut", "Iconic hand grinder with conical Nitro Blade burrs; one of the most consistent hand grinders made. Walnut finish, light use, always stored dry in its box.", 22, ItemType.Auction, ItemCondition.Used, 110m, null, 165m, 9, 4, 6.5m, false, true), "photo-1495474472287-4d71bcdd2085"),
            (new SeedItem("lens", "Canon EF 50mm f/1.4 USM Prime Lens", "Classic fast prime, razor-thin depth of field and creamy bokeh. Glass clean, autofocus smooth, front and rear caps plus hood. Works on all EF bodies, adapter for RF.", 2, ItemType.Auction, ItemCondition.Used, 145m, 210m, 175m, 4, 26, 12m, false, false), "photo-1510127034890-ba27508e9f1c"),
            (new SeedItem("bag", "Leather Weekender Duffle — Cognac", "Full-grain cowhide weekender with brass hardware and cotton lining. Handmade, ages beautifully; carry strap and dust bag included. Slight patina on the base from two trips.", 19, ItemType.FixedPrice, ItemCondition.Refurbished, 225m, 225m, 0m, 0, 168, 15m, false, false), "photo-1548036328-c9fa89d128fa"),
            (new SeedItem("chair", "Vitra Eames DSW Side Chair — White Shell", "Design icon with white polypropylene shell on an oak dowel base, genuine Vitra, stamped underneath. One tiny scuff on the rear edge, otherwise excellent.", 21, ItemType.FixedPrice, ItemCondition.Used, 180m, 180m, 0m, 0, 144, 0m, true, false), "photo-1503602642458-232111445657"),
            (new SeedItem("lamp", "Anglepoise Type 75 Desk Lamp", "Articulated desk lamp in matte black with the original weighted base and shade. Rewired cord, switch crisp. Compact footprint, great reading light.", 23, ItemType.Auction, ItemCondition.Refurbished, 55m, null, 72m, 3, 15, 8m, false, false), "photo-1507473885765-e6ed057f782c"),
        };

        var createdItems = new List<(Item Item, SeedItem Seed)>();

        foreach (var (s, photoId) in seed)
        {
            var photoPath = Path.Combine(seedDir, s.Slug + ".jpg");
            var photoUrl = $"/uploads/seed/{s.Slug}.jpg";
            if (!File.Exists(photoPath))
            {
                if (!await TryDownloadAsync($"https://images.unsplash.com/{photoId}?w=1200&q=80", photoPath, logger))
                {
                    photoUrl = string.Empty;
                }
            }

            var ending = s.EndsInHours > 0;
            var item = new Item
            {
                Title = s.Title,
                Description = s.Description,
                StartPrice = s.StartPrice,
                BuyItNowEnabled = s.BuyItNowPrice.HasValue,
                BuyItNowPrice = s.BuyItNowPrice,
                ReservePrice = s.ReserveMet ? s.StartPrice * 1.5m : null,
                ReserveMet = s.ReserveMet,
                BestOfferEnabled = s.Type == ItemType.FixedPrice,
                Type = s.Type,
                Condition = s.Condition,
                PrimaryImageUrl = photoUrl,
                OwnerId = sellerId,
                CategoryId = s.CategoryId,
                AuctionStart = ending ? now.AddHours(-(72 - s.EndsInHours)) : null,
                AuctionEnd = ending ? now.AddHours(s.EndsInHours) : null,
                CurrentHighestBid = s.CurrentHighestBid,
                ShippingType = s.FreeShipping ? ShippingType.Free : ShippingType.FlatRate,
                ShippingCost = s.ShippingCost,
                FreeShipping = s.FreeShipping,
                ShippingCostResponsible = s.FreeShipping ? CostResponsible.Seller : CostResponsible.Buyer,
                ReturnPolicy = ReturnPolicyType.MoneyBack,
                ReturnDays = 14,
                Status = ItemStatus.Active,
                CreatedAt = now.AddHours(-(80 - s.EndsInHours)),
                UpdatedAt = now.AddHours(-2),
            };

            if (!string.IsNullOrEmpty(photoUrl))
            {
                item.Images.Add(new ItemImage
                {
                    FileName = Path.GetFileName(photoUrl),
                    FilePath = photoUrl,
                    AltText = s.Title,
                    DisplayOrder = 0,
                    UploadedAt = item.CreatedAt,
                });
            }

            createdItems.Add((item, s));
            db.Items.Add(item);
        }

        await db.SaveChangesAsync();

        // Bids: spread across bidders, monotonically increasing, ending at CurrentHighestBid.
        foreach (var (item, s) in createdItems)
        {
            if (s.BidCount <= 0 || s.CurrentHighestBid <= 0) continue;
            var step = (s.CurrentHighestBid - s.StartPrice) / Math.Max(1, s.BidCount);
            for (var i = 1; i <= s.BidCount; i++)
            {
                var bidder = bidderIds[(i - 1) % bidderIds.Count];
                db.Bids.Add(new Bid
                {
                    ItemId = item.Id,
                    UserId = bidder,
                    Amount = Math.Round(s.StartPrice + step * i, 2),
                    PlacedAt = now.AddHours(-(s.BidCount - i) * 3 - 1),
                });
            }
        }

        await db.SaveChangesAsync();
        logger?.LogInformation("Seeded {Count} demo catalog listings.", createdItems.Count);
    }

    private static async Task<bool> TryDownloadAsync(string url, string destinationPath, ILogger? logger)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("BidByBits-DemoSeeder/1.0");
            var bytes = await http.GetByteArrayAsync(url);
            if (bytes.Length < 1024) return false;
            await File.WriteAllBytesAsync(destinationPath, bytes);
            return true;
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Demo catalog photo download failed for {Url}", url);
            return false;
        }
    }
}
