using BidByBits.Data;
using BidByBits.Data.Models;
using BidByBits.Data.Models.Dtos;
using BidByBits.Data.Resources;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using System.Text.RegularExpressions;

namespace BidByBits.Services.Items;

public class ItemService : IItemService
{
    private readonly ApplicationDbContext _db;
    private readonly IWebHostEnvironment _env;
    private readonly IStringLocalizer<SharedResource> _localizer;
    private const int MaxFileSize = 5 * 1024 * 1024; // 5MB
    private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp", ".gif" };

    public ItemService(ApplicationDbContext db, IWebHostEnvironment env, IStringLocalizer<SharedResource> localizer)
    {
        _db = db;
        _env = env;
        _localizer = localizer;
    }

    public async Task<(bool Success, string? Error, ItemDetailDto? Data)> CreateItemAsync(int ownerId, CreateItemDto dto)
    {
        var owner = await _db.Users.FindAsync(ownerId);
        if (owner is null || !owner.IsActive)
            return (false, _localizer["Err_OwnerNotFound"], null);

        var category = await _db.Categories.FindAsync(dto.CategoryId);
        if (category is null)
            return (false, _localizer["Err_InvalidCategory"], null);

        if (dto.StartPrice <= 0)
            return (false, _localizer["Err_StartPricePositive"], null);

        if (dto.BuyItNowPrice.HasValue && dto.BuyItNowPrice.Value < dto.StartPrice)
            return (false, _localizer["Err_BuyItNowLessThanStart"], null);

        if (dto.ReservePrice.HasValue && dto.ReservePrice.Value < dto.StartPrice)
            return (false, _localizer["Err_ReserveLessThanStart"], null);

        DateTime? auctionEnd = null;
        if (dto.Type == ItemType.Auction)
        {
            auctionEnd = DateTime.UtcNow.AddDays(7);
        }

        if (dto.Images != null && dto.Images.Count > 0)
        {
            // Fail fast when none of the uploaded files is a usable image:
            // otherwise the item would be created first and then rolled back,
            // and a retry would duplicate the listing.
            var hasValidImage = dto.Images.Any(f =>
                f is not null && f.Length > 0 && f.Length <= MaxFileSize &&
                AllowedExtensions.Contains(Path.GetExtension(f.FileName).ToLowerInvariant()));
            if (!hasValidImage)
                return (false, _localizer["Err_SaveImagesFailed"], null);
        }

        var item = new Item
        {
            Title = dto.Title.Trim(),
            Description = dto.Description,
            StartPrice = dto.StartPrice,
            BuyItNowEnabled = dto.BuyItNowEnabled,
            BuyItNowPrice = dto.BuyItNowPrice,
            ReservePrice = dto.ReservePrice,
            BestOfferEnabled = dto.BestOfferEnabled,
            Type = dto.Type,
            Condition = dto.Condition,
            OwnerId = ownerId,
            CategoryId = dto.CategoryId,
            AuctionStart = null,
            AuctionEnd = auctionEnd,
            CurrentHighestBid = 0,
            ShippingType = dto.ShippingType,
            ShippingCost = dto.FreeShipping ? 0 : (dto.ShippingCost > 0 ? dto.ShippingCost : 2.99m),
            FreeShipping = dto.FreeShipping,
            PickupLocation = dto.PickupLocation?.Trim(),
            ShippingCostResponsible = dto.ShippingCostResponsible,
            ReturnPolicy = dto.ReturnPolicy,
            ReturnDays = dto.ReturnDays,
            ShippingDetails = dto.ShippingDetails?.Trim(),
            Status = ItemStatus.Active
        };

        _db.Items.Add(item);
        await _db.SaveChangesAsync();

        if (dto.Images != null && dto.Images.Count > 0)
        {
            var uploadResults = await SaveImagesAsync(item.Id, dto.Images);
            if (!uploadResults.Any())
            {
                // Nothing could be saved after all — don't leave an orphaned
                // listing behind (the item is already committed at this point).
                _db.Items.Remove(item);
                await _db.SaveChangesAsync();
                return (false, _localizer["Err_SaveImagesFailed"], null);
            }
        }

        var detail = MapToDetailDto(await _db.Items
            .Include(i => i.Owner)
            .Include(i => i.Category)
            .Include(i => i.Images)
            .Include(i => i.Bids).ThenInclude(b => b.User)
            .FirstAsync(i => i.Id == item.Id));
        return (true, null, detail);
    }

    public async Task<(bool Success, string? Error, ItemDetailDto? Data)> GetItemAsync(int itemId)
    {
        var item = await _db.Items
            .Include(i => i.Owner)
            .Include(i => i.Category)
            .Include(i => i.Images)
            .Include(i => i.Bids).ThenInclude(b => b.User)
            .FirstOrDefaultAsync(i => i.Id == itemId);

        if (item is null)
            return (false, _localizer["Err_ItemNotFound"], null);

        return (true, null, MapToDetailDto(item));
    }

    public async Task<(bool Success, string? Error, ItemListDto Data)> GetUserItemsAsync(int userId, string? status = null, int page = 1, int pageSize = 20)
    {
        var query = _db.Items
            .Include(i => i.Category)
            .Include(i => i.Bids) // MapToSummaryDto reports BidCount
            .Where(i => i.OwnerId == userId && i.Status != ItemStatus.Cancelled);

        if (!string.IsNullOrEmpty(status) && Enum.TryParse<ItemStatus>(status, ignoreCase: true, out var parsedStatus))
            query = query.Where(i => i.Status == parsedStatus);

        var totalCount = await query.CountAsync();
        var items = await query
            .OrderByDescending(i => i.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var result = new ItemListDto
        {
            Items = items.Select(MapToSummaryDto).ToList(),
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
        };
        return (true, null, result);
    }

    public async Task<(bool Success, string? Error, ItemDetailDto? Data)> UpdateItemAsync(int itemId, int ownerId, UpdateItemDto dto)
    {
        var item = await _db.Items.FindAsync(itemId);
        if (item is null)
            return (false, _localizer["Err_ItemNotFound"], null);

        if (item.OwnerId != ownerId)
            return (false, _localizer["Err_NotOwner"], null);

        if (item.Status == ItemStatus.Sold || item.Status == ItemStatus.Cancelled)
        {
            // Localize the status noun instead of leaking the raw enum name
            // ("sold"/"cancelled") into the message. EnumResourceKeys lives
            // in the web project, so the mapping is repeated here to keep
            // the service layer free of a web dependency.
            var statusKey = item.Status switch
            {
                ItemStatus.Active => "ItemStatus_Active",
                ItemStatus.Sold => "ItemStatus_Sold",
                ItemStatus.Expired => "ItemStatus_Expired",
                ItemStatus.Cancelled => "ItemStatus_Cancelled",
                _ => null
            };
            var statusName = statusKey is null ? item.Status.ToString() : _localizer[statusKey].Value;
            return (false, _localizer["Err_CannotUpdateStatus", statusName], null);
        }

        if (dto.CategoryId.HasValue)
        {
            var category = await _db.Categories.FindAsync(dto.CategoryId.Value);
            if (category is null)
                return (false, _localizer["Err_InvalidCategory"], null);
        }

        if (dto.Title != null)
        {
            item.Title = dto.Title.Trim();
            if (item.Title.Length < 3 || item.Title.Length > 80)
                return (false, _localizer["Err_TitleLength"], null);
        }

        if (dto.Description != null)
            item.Description = dto.Description;

        if (dto.CategoryId.HasValue)
            item.CategoryId = dto.CategoryId.Value;

        if (dto.Condition.HasValue)
            item.Condition = dto.Condition.Value;

        var newStartPrice = dto.StartPrice ?? item.StartPrice;
        if (newStartPrice <= 0)
            return (false, _localizer["Err_StartPricePositive"], null);

        if (dto.StartPrice.HasValue && dto.StartPrice.Value != item.StartPrice)
        {
            if (item.CurrentHighestBid > 0)
                return (false, _localizer["Err_PriceLockedByBids"], null);
            item.StartPrice = dto.StartPrice.Value;
            newStartPrice = dto.StartPrice.Value;
        }

        if (dto.BuyItNowPrice.HasValue)
        {
            if (dto.BuyItNowPrice.Value < newStartPrice)
                return (false, _localizer["Err_BuyItNowLessThanStart"], null);
            item.BuyItNowPrice = dto.BuyItNowPrice.Value;
        }

        if (dto.ReservePrice.HasValue)
        {
            if (dto.ReservePrice.Value < newStartPrice)
                return (false, _localizer["Err_ReserveLessThanStart"], null);
            item.ReservePrice = dto.ReservePrice;
        }

        if (dto.BuyItNowEnabled.HasValue)
            item.BuyItNowEnabled = dto.BuyItNowEnabled.Value;

        if (dto.BestOfferEnabled.HasValue)
            item.BestOfferEnabled = dto.BestOfferEnabled.Value;

        if (dto.ShippingType.HasValue)
            item.ShippingType = dto.ShippingType.Value;
        if (dto.ShippingCost.HasValue)
            item.ShippingCost = dto.FreeShipping == true ? 0 : dto.ShippingCost.Value;
        if (dto.FreeShipping.HasValue)
            item.FreeShipping = dto.FreeShipping.Value;
        if (dto.PickupLocation != null)
            item.PickupLocation = dto.PickupLocation.Trim();
        if (dto.ShippingCostResponsible.HasValue)
            item.ShippingCostResponsible = dto.ShippingCostResponsible.Value;
        if (dto.ReturnPolicy.HasValue)
            item.ReturnPolicy = dto.ReturnPolicy.Value;
        if (dto.ReturnDays.HasValue)
            item.ReturnDays = dto.ReturnDays.Value;
        if (dto.ShippingDetails != null)
            item.ShippingDetails = dto.ShippingDetails.Trim();

        if (dto.Status.HasValue)
        {
            var newStatus = dto.Status.Value;
            if (newStatus is ItemStatus.Sold or ItemStatus.Cancelled)
            {
                item.Status = newStatus;
            }
            else if (newStatus == ItemStatus.Active && item.Status != ItemStatus.Active)
            {
                return (false, _localizer["Err_CannotReactivate"], null);
            }
        }

        if (dto.Images != null && dto.Images.Count > 0)
        {
            await SaveImagesAsync(item.Id, dto.Images);
        }

        if (dto.RemoveImageIds != null && dto.RemoveImageIds.Any())
        {
            var images = await _db.ItemImages.Where(i => i.ItemId == item.Id && dto.RemoveImageIds.Contains(i.Id)).ToListAsync();
            foreach (var img in images)
            {
                var physicalPath = Path.Combine(_env.WebRootPath, img.FilePath.TrimStart('/'));
                if (File.Exists(physicalPath))
                    File.Delete(physicalPath);
                _db.ItemImages.Remove(img);
            }
        }

        item.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        var detail = await GetItemAsync(item.Id);
        return detail;
    }

    public async Task<(bool Success, string? Error)> DeleteItemAsync(int itemId, int ownerId)
    {
        var item = await _db.Items.FindAsync(itemId);
        if (item is null)
            return (false, _localizer["Err_ItemNotFound"]);

        if (item.OwnerId != ownerId)
            return (false, _localizer["Err_NotOwner"]);

        // Orders carry a Restrict FK on ItemId, so deleting any item that
        // has even one order (Cancelled included) would throw a
        // DbUpdateException 500 — after the image files below are already
        // gone. Refuse up front instead.
        if (await _db.Orders.AnyAsync(o => o.ItemId == itemId))
            return (false, _localizer["Err_ItemHasOrders"]);

        var images = await _db.ItemImages.Where(i => i.ItemId == item.Id).ToListAsync();
        foreach (var img in images)
        {
            var physicalPath = Path.Combine(_env.WebRootPath, img.FilePath.TrimStart('/'));
            if (File.Exists(physicalPath))
                File.Delete(physicalPath);
        }

        _db.Items.Remove(item);
        await _db.SaveChangesAsync();

        return (true, null);
    }

    public async Task<ImageUploadResultDto> UploadImageAsync(int itemId, int ownerId, IFormFile file, string altText = "", int? displayOrder = null)
    {
        var item = await _db.Items.FirstOrDefaultAsync(i => i.Id == itemId && i.OwnerId == ownerId);
        if (item is null)
            throw new UnauthorizedAccessException("Item not found or you don't own it.");

        if (file is null || file.Length == 0)
            throw new ArgumentException("No file provided.");

        if (file.Length > MaxFileSize)
            throw new ArgumentException($"File size exceeds {MaxFileSize / 1024 / 1024}MB limit.");

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext))
            throw new ArgumentException($"Invalid file type. Allowed: {string.Join(", ", AllowedExtensions)}");

        var fileName = $"{Guid.NewGuid()}{ext}";
        var uploadDir = Path.Combine(_env.WebRootPath, "uploads", "items", itemId.ToString());
        Directory.CreateDirectory(uploadDir);
        var filePath = Path.Combine(uploadDir, fileName);

        using var stream = new FileStream(filePath, FileMode.Create);
        await file.CopyToAsync(stream);

        var dbImage = new ItemImage
        {
            ItemId = itemId,
            FileName = file.FileName,
            FilePath = $"/uploads/items/{itemId}/{fileName}",
            AltText = altText,
            DisplayOrder = displayOrder ?? (await _db.ItemImages.Where(i => i.ItemId == itemId).CountAsync()) + 1
        };

        _db.ItemImages.Add(dbImage);
        await _db.SaveChangesAsync();

        if (dbImage.DisplayOrder == 1 && string.IsNullOrEmpty(item.PrimaryImageUrl))
        {
            item.PrimaryImageUrl = dbImage.FilePath;
            await _db.SaveChangesAsync();
        }

        return new ImageUploadResultDto
        {
            ImageId = dbImage.Id,
            Url = dbImage.FilePath,
            FileName = file.FileName
        };
    }

    public async Task<(bool Success, string? Error)> RemoveImageAsync(int imageId, int itemId, int ownerId)
    {
        var item = await _db.Items.FirstOrDefaultAsync(i => i.Id == itemId && i.OwnerId == ownerId);
        if (item is null)
            return (false, _localizer["Err_ItemNotFound"]);

        var image = await _db.ItemImages.FirstOrDefaultAsync(i => i.Id == imageId && i.ItemId == itemId);
        if (image is null)
            return (false, _localizer["Err_ImageNotFound"]);

        var physicalPath = Path.Combine(_env.WebRootPath, image.FilePath.TrimStart('/'));
        if (File.Exists(physicalPath))
            File.Delete(physicalPath);

        _db.ItemImages.Remove(image);
        await _db.SaveChangesAsync();

        return (true, null);
    }

    public async Task<List<CategoryTreeDto>> GetCategoryTreeAsync()
    {
        var allCategories = await _db.Categories
            .OrderBy(c => c.Name)
            .ToListAsync();

        var categoryMap = allCategories.ToDictionary(c => c.Id, c => new CategoryTreeDto
        {
            Id = c.Id,
            Name = c.Name,
            ParentId = c.ParentId,
            Children = new List<CategoryTreeDto>()
        });

        var roots = new List<CategoryTreeDto>();
        foreach (var cat in categoryMap.Values)
        {
            if (cat.ParentId.HasValue && categoryMap.TryGetValue(cat.ParentId.Value, out var parent))
                parent.Children.Add(cat);
            else
                roots.Add(cat);
        }

        // Safety net: rows trapped in a parent cycle (only hand-crafted data
        // can produce them — the seeder and API cannot) are unreachable from
        // any root and would silently vanish from the tree. Surface them as
        // roots, detaching each from its (also trapped) parent so the
        // structure stays cycle-free; mirrors GetAllCategoriesFlatAsync.
        var reached = new HashSet<int>();
        void MarkReached(CategoryTreeDto node)
        {
            if (!reached.Add(node.Id)) return;
            foreach (var child in node.Children)
                MarkReached(child);
        }
        foreach (var root in roots)
            MarkReached(root);

        foreach (var trapped in categoryMap.Values.Where(c => !reached.Contains(c.Id)).OrderBy(c => c.Id))
        {
            if (trapped.ParentId.HasValue
                && categoryMap.TryGetValue(trapped.ParentId.Value, out var trappedParent)
                && !reached.Contains(trappedParent.Id))
            {
                trappedParent.Children.Remove(trapped);
            }
            roots.Add(trapped);
        }

        // Active listing counts aggregated up the tree, so a parent category
        // reports everything listed anywhere in its branch.
        var ownCounts = (await _db.Items
            .Where(i => i.Status == ItemStatus.Active)
            .GroupBy(i => i.CategoryId)
            .Select(g => new { CategoryId = g.Key, Count = g.Count() })
            .ToListAsync())
            .ToDictionary(g => g.CategoryId, g => g.Count);

        foreach (var root in roots)
            AggregateItemCount(root, ownCounts);

        return roots;
    }

    private static int AggregateItemCount(CategoryTreeDto node, Dictionary<int, int> ownCounts)
    {
        node.ItemCount = ownCounts.GetValueOrDefault(node.Id);
        foreach (var child in node.Children)
            node.ItemCount += AggregateItemCount(child, ownCounts);
        return node.ItemCount;
    }

    public async Task<List<CategoryFlatDto>> GetAllCategoriesFlatAsync()
    {
        var all = await _db.Categories.AsNoTracking().ToListAsync();
        var childrenOf = all
            .Where(c => c.ParentId.HasValue)
            .GroupBy(c => c.ParentId!.Value)
            .ToDictionary(g => g.Key, g => g.OrderBy(c => c.Name, StringComparer.Ordinal).ToList());

        // Depth-first in tree order with the full "Parent > Child > …" path,
        // so dropdowns read top-down instead of interleaving hierarchy levels.
        var result = new List<CategoryFlatDto>();
        var seen = new HashSet<int>();
        foreach (var root in all.Where(c => c.ParentId is null).OrderBy(c => c.Name, StringComparer.Ordinal))
            AppendCategoryFlat(root, childrenOf, null, null, result, seen);

        // Safety net: any category whose parent chain never reaches a root
        // (orphaned/cyclic rows) still gets listed.
        foreach (var orphan in all.Where(c => !seen.Contains(c.Id)).OrderBy(c => c.Name, StringComparer.Ordinal))
        {
            seen.Add(orphan.Id);
            var parentName = orphan.ParentId.HasValue
                ? all.FirstOrDefault(c => c.Id == orphan.ParentId.Value)?.Name
                : null;
            result.Add(new CategoryFlatDto { Id = orphan.Id, Name = orphan.Name, ParentName = parentName, Path = orphan.Name });
        }

        return result;
    }

    private static void AppendCategoryFlat(
        Category category, Dictionary<int, List<Category>> childrenOf,
        Category? parent, string? parentPath,
        List<CategoryFlatDto> result, HashSet<int> seen)
    {
        if (!seen.Add(category.Id)) return; // cycle guard

        var path = parentPath is null ? category.Name : parentPath + " > " + category.Name;
        result.Add(new CategoryFlatDto
        {
            Id = category.Id,
            Name = category.Name,
            ParentName = parent?.Name,
            Path = path
        });

        if (childrenOf.TryGetValue(category.Id, out var children))
            foreach (var child in children)
                AppendCategoryFlat(child, childrenOf, category, path, result, seen);
    }

    /// <summary>
    /// Suggests a category for a product title by scoring every category's
    /// seeded keywords and name tokens against the title. The strongest match
    /// wins (ties prefer the deeper, more specific category); below
    /// <see cref="MinSuggestScore"/> nothing is suggested.
    /// </summary>
    public async Task<CategorySuggestDto?> SuggestCategoryAsync(string? title)
    {
        if (string.IsNullOrWhiteSpace(title)) return null;

        var categories = await _db.Categories.AsNoTracking().OrderBy(c => c.Id).ToListAsync();
        if (categories.Count == 0) return null;

        var catMap = categories.ToDictionary(c => c.Id);
        var titleLower = title.ToLowerInvariant();
        var words = new HashSet<string>(
            Regex.Matches(titleLower, "[a-z0-9]+").Select(m => m.Value), StringComparer.Ordinal);

        Category? best = null;
        var bestScore = 0;
        var bestDepth = -1;

        foreach (var category in categories)
        {
            var depth = GetCategoryDepth(category, catMap);
            var score = ScoreCategoryMatch(category, titleLower, words) + depth;
            // Strongest match wins; ties prefer the more specific category.
            // Iteration order (Id) keeps the result deterministic.
            if (score > bestScore || (score == bestScore && depth > bestDepth))
            {
                bestScore = score;
                best = category;
                bestDepth = depth;
            }
        }

        if (best is null || bestScore < MinSuggestScore) return null;

        return new CategorySuggestDto
        {
            Id = best.Id,
            Name = best.Name,
            Path = BuildCategoryPath(best, catMap)
        };
    }

    private const int MinSuggestScore = 3;

    private static readonly HashSet<string> CategoryStopWords =
        new(StringComparer.Ordinal) { "and", "the", "for", "with", "from" };

    private static int ScoreCategoryMatch(Category category, string titleLower, HashSet<string> words)
    {
        var score = 0;

        // Category-name tokens: an exact word hit is strong, a prefix hit weaker.
        foreach (var token in Tokenize(category.Name))
        {
            foreach (var word in words)
            {
                if (string.Equals(word, token, StringComparison.Ordinal))
                {
                    score += 3;
                    break;
                }
                if (token.Length >= 4 && word.Length >= 4 &&
                    (token.StartsWith(word, StringComparison.Ordinal) || word.StartsWith(token, StringComparison.Ordinal)))
                {
                    score += 2;
                    break;
                }
            }
        }

        // Seeded keywords: a phrase hit in the title beats a single-word hit.
        if (!string.IsNullOrWhiteSpace(category.Keywords))
        {
            foreach (var keyword in category.Keywords.Split(
                         ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var kw = keyword.ToLowerInvariant();
                if (kw.Length == 0) continue;
                if (titleLower.Contains(kw, StringComparison.Ordinal))
                {
                    score += 4;
                }
                else if (words.Contains(kw))
                {
                    score += 3;
                }
                else if (kw.Length >= 4 && words.Any(w => w.Length >= 4 &&
                    (w.StartsWith(kw, StringComparison.Ordinal) || kw.StartsWith(w, StringComparison.Ordinal))))
                {
                    score += 1;
                }
            }
        }

        return score;
    }

    private static IEnumerable<string> Tokenize(string text) =>
        Regex.Matches(text.ToLowerInvariant(), "[a-z0-9]+")
            .Select(m => m.Value)
            .Where(t => t.Length >= 3 && !CategoryStopWords.Contains(t));

    private static int GetCategoryDepth(Category category, Dictionary<int, Category> catMap)
    {
        var depth = 0;
        var current = category;
        var guard = 0;
        while (current.ParentId.HasValue && guard++ < 16 &&
               catMap.TryGetValue(current.ParentId.Value, out var parent))
        {
            depth++;
            current = parent;
        }
        return depth;
    }

    private static string BuildCategoryPath(Category category, Dictionary<int, Category> catMap)
    {
        var segments = new List<string>();
        var current = category;
        var guard = 0;
        while (current is not null && guard++ < 16)
        {
            segments.Add(current.Name);
            current = current.ParentId.HasValue && catMap.TryGetValue(current.ParentId.Value, out var parent)
                ? parent
                : null;
        }
        segments.Reverse();
        return string.Join(" > ", segments);
    }

    /// <summary>
    /// Home-page highlights computed over the whole catalogue: the flagship
    /// live auction plus the total count of active auctions — not derived
    /// from whatever page of newest listings the grid happens to show.
    /// </summary>
    public async Task<HomeHighlightsDto> GetHomeHighlightsAsync()
    {
        var now = DateTime.UtcNow;

        var activeAuctionQuery = _db.Items
            .Include(i => i.Category)
            .Include(i => i.Bids)
            .Where(i => i.Type == ItemType.Auction && i.Status == ItemStatus.Active);

        var activeAuctionCount = await activeAuctionQuery.CountAsync();

        // Feature the most premium live lot (highest bid, then most bids) so
        // the hero shows a flagship auction with a comfortable runway; fall
        // back to soonest-ending when nothing has bids yet.
        var liveLot = await activeAuctionQuery
            .Where(i => i.AuctionEnd.HasValue && i.AuctionEnd.Value > now)
            .OrderByDescending(i => i.CurrentHighestBid)
            .ThenByDescending(i => i.Bids.Count)
            .ThenBy(i => i.AuctionEnd)
            .FirstOrDefaultAsync();

        return new HomeHighlightsDto
        {
            LiveLot = liveLot is null ? null : MapToSummaryDto(liveLot),
            ActiveAuctionCount = activeAuctionCount
        };
    }

    public async Task<(bool Success, string? Error, ItemListDto Data)> SearchItemsAsync(
        string? query, int? categoryId, ItemType? type, ItemCondition? condition,
        decimal? minPrice, decimal? maxPrice, bool? bestOffer, string? sortBy,
        int page = 1, int pageSize = 20)
    {
        var queryable = _db.Items
            .Include(i => i.Category)
            .Include(i => i.Bids)
            .Where(i => i.Status == ItemStatus.Active);

        if (!string.IsNullOrWhiteSpace(query))
        {
            var q = query.ToLower();
            queryable = queryable.Where(i =>
                i.Title.ToLower().Contains(q) ||
                i.Description.ToLower().Contains(q));
        }

        if (categoryId.HasValue)
        {
            // A category filter matches the selected category and everything
            // below it, so picking a top-level category shows the whole branch.
            var allCats = await _db.Categories.Select(c => new { c.Id, c.ParentId }).ToListAsync();
            var childrenMap = allCats
                .Where(c => c.ParentId.HasValue)
                .GroupBy(c => c.ParentId!.Value)
                .ToDictionary(g => g.Key, g => g.Select(x => x.Id).ToList());

            var branchIds = new HashSet<int> { categoryId.Value };
            var frontier = new Queue<int>();
            frontier.Enqueue(categoryId.Value);
            while (frontier.Count > 0)
            {
                var current = frontier.Dequeue();
                if (childrenMap.TryGetValue(current, out var children))
                    foreach (var childId in children)
                        if (branchIds.Add(childId))
                            frontier.Enqueue(childId);
            }

            queryable = queryable.Where(i => branchIds.Contains(i.CategoryId));
        }

        if (type.HasValue)
            queryable = queryable.Where(i => i.Type == type.Value);

        if (condition.HasValue)
            queryable = queryable.Where(i => i.Condition == condition.Value);

        if (minPrice.HasValue)
            queryable = queryable.Where(i => i.StartPrice >= minPrice.Value);

        if (maxPrice.HasValue)
            queryable = queryable.Where(i => i.StartPrice <= maxPrice.Value);

        if (bestOffer == true)
            queryable = queryable.Where(i => i.BestOfferEnabled);

        queryable = sortBy?.ToLower() switch
        {
            "price_asc" => queryable.OrderBy(i => i.StartPrice),
            "price_desc" => queryable.OrderByDescending(i => i.StartPrice),
            "newest" => queryable.OrderByDescending(i => i.CreatedAt),
            "ending_soon" => queryable.Where(i => i.AuctionEnd.HasValue).OrderBy(i => i.AuctionEnd),
            _ => queryable.OrderByDescending(i => i.CreatedAt)
        };

        var totalCount = await queryable.CountAsync();
        var items = await queryable
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

        return (true, null, new ItemListDto
        {
            Items = items.Select(MapToSummaryDto).ToList(),
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize,
            TotalPages = totalPages
        });
    }

    private async Task<List<ItemImage>> SaveImagesAsync(int itemId, IFormFileCollection files)
    {
        var saved = new List<ItemImage>();
        var existingCount = await _db.ItemImages.Where(i => i.ItemId == itemId).CountAsync();

        var uploadDir = Path.Combine(_env.WebRootPath, "uploads", "items", itemId.ToString());
        Directory.CreateDirectory(uploadDir);

        foreach (var file in files)
        {
            if (file is null || file.Length == 0) continue;

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!AllowedExtensions.Contains(ext)) continue;

            if (file.Length > MaxFileSize) continue;

            var fileName = $"{Guid.NewGuid()}{ext}";
            var filePath = Path.Combine(uploadDir, fileName);

            using var stream = new FileStream(filePath, FileMode.Create);
            await file.CopyToAsync(stream);

            var dbImage = new ItemImage
            {
                ItemId = itemId,
                FileName = file.FileName,
                FilePath = $"/uploads/items/{itemId}/{fileName}",
                AltText = file.FileName,
                DisplayOrder = existingCount + saved.Count + 1
            };

            _db.ItemImages.Add(dbImage);
            saved.Add(dbImage);
        }

        if (saved.Any())
            await _db.SaveChangesAsync();

        return saved;
    }

    private ItemDetailDto MapToDetailDto(Item item)
    {
        return new ItemDetailDto
        {
            Id = item.Id,
            Title = item.Title,
            Description = item.Description,
            StartPrice = item.StartPrice,
            BuyItNowEnabled = item.BuyItNowEnabled,
            BuyItNowPrice = item.BuyItNowPrice,
            ReservePrice = item.ReservePrice,
            ReserveMet = item.ReserveMet,
            BestOfferEnabled = item.BestOfferEnabled,
            Type = item.Type,
            Condition = item.Condition,
            PrimaryImageUrl = item.PrimaryImageUrl,
            OwnerId = item.OwnerId,
            OwnerDisplayName = item.Owner.DisplayName,
            CategoryId = item.CategoryId,
            CategoryName = item.Category.Name,
            AuctionStart = item.AuctionStart,
            AuctionEnd = item.AuctionEnd,
            CurrentHighestBid = item.CurrentHighestBid,
            BidCount = item.Bids.Count,
            ShippingType = item.ShippingType,
            ShippingCost = item.ShippingCost,
            FreeShipping = item.FreeShipping,
            PickupLocation = item.PickupLocation,
            ShippingCostResponsible = item.ShippingCostResponsible,
            ReturnPolicy = item.ReturnPolicy,
            ReturnDays = item.ReturnDays,
            ShippingDetails = item.ShippingDetails,
            Status = item.Status,
            CreatedAt = item.CreatedAt,
            UpdatedAt = item.UpdatedAt,
            Images = item.Images.Select(i => new ItemImageDto
            {
                Id = i.Id,
                FileName = i.FileName,
                Url = i.FilePath,
                AltText = i.AltText,
                DisplayOrder = i.DisplayOrder
            }).ToList(),
            BidHistory = item.Bids
                .OrderByDescending(b => b.PlacedAt)
                .Take(50)
                .Select(b => new BidHistoryDto
                {
                    Id = b.Id,
                    UserName = b.User?.DisplayName ?? "Unknown",
                    Amount = b.Amount,
                    PlacedAt = b.PlacedAt
                })
                .ToList()
        };
    }

    private ItemSummaryDto MapToSummaryDto(Item item)
    {
        return new ItemSummaryDto
        {
            Id = item.Id,
            Title = item.Title,
            StartPrice = item.StartPrice,
            BuyItNowEnabled = item.BuyItNowEnabled,
            BuyItNowPrice = item.BuyItNowPrice,
            Type = item.Type,
            Condition = item.Condition,
            PrimaryImageUrl = item.PrimaryImageUrl,
            CategoryName = item.Category.Name,
            CurrentHighestBid = item.CurrentHighestBid,
            BidCount = item.Bids.Count,
            AuctionEnd = item.AuctionEnd,
            Status = item.Status,
            CreatedAt = item.CreatedAt
        };
    }
}
