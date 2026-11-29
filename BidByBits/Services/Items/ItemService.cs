using BidByBits.Data;
using BidByBits.Data.Models;
using BidByBits.Models.Dtos;
using Microsoft.EntityFrameworkCore;

namespace BidByBits.Services.Items;

public interface IItemService
{
    Task<(bool Success, string? Error, ItemDetailDto? Data)> CreateItemAsync(int ownerId, CreateItemDto dto);
    Task<(bool Success, string? Error, ItemDetailDto? Data)> GetItemAsync(int itemId);
    Task<(bool Success, string? Error, List<ItemSummaryDto> Data)> GetUserItemsAsync(int userId, string? status = null, int page = 1, int pageSize = 20);
    Task<(bool Success, string? Error, ItemDetailDto? Data)> UpdateItemAsync(int itemId, int ownerId, UpdateItemDto dto);
    Task<(bool Success, string? Error)> DeleteItemAsync(int itemId, int ownerId);
    Task<ImageUploadResultDto> UploadImageAsync(int itemId, int ownerId, IFormFile file, string altText = "", int? displayOrder = null);
    Task<(bool Success, string? Error)> RemoveImageAsync(int imageId, int itemId, int ownerId);
    Task<List<CategoryTreeDto>> GetCategoryTreeAsync();
    Task<List<CategoryFlatDto>> GetAllCategoriesFlatAsync();
    Task<(bool Success, string? Error, ItemListDto Data)> SearchItemsAsync(string? query, int? categoryId, ItemType? type, ItemCondition? condition, decimal? minPrice, decimal? maxPrice, bool? bestOffer, string? sortBy, int page = 1, int pageSize = 20);
}

public class ItemService : IItemService
{
    private readonly ApplicationDbContext _db;
    private readonly IWebHostEnvironment _env;
    private const int MaxFileSize = 5 * 1024 * 1024; // 5MB
    private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp", ".gif" };

    public ItemService(ApplicationDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    public async Task<(bool Success, string? Error, ItemDetailDto? Data)> CreateItemAsync(int ownerId, CreateItemDto dto)
    {
        // Validate owner exists
        var owner = await _db.Users.FindAsync(ownerId);
        if (owner is null || !owner.IsActive)
            return (false, "Owner not found or inactive.", null);

        // Validate category exists
        var category = await _db.Categories.FindAsync(dto.CategoryId);
        if (category is null)
            return (false, "Invalid category.", null);

        // Validate pricing
        if (dto.StartPrice <= 0)
            return (false, "Start price must be greater than 0.", null);

        if (dto.BuyItNowPrice.HasValue && dto.BuyItNowPrice.Value < dto.StartPrice)
            return (false, "Buy It Now price cannot be less than start price.", null);

        if (dto.ReservePrice.HasValue && dto.ReservePrice.Value < dto.StartPrice)
            return (false, "Reserve price cannot be less than start price.", null);

        // Validate auction vs fixed price
        if (dto.Type == ItemType.Auction && dto.Duration == DurationOption.Custom)
        {
            // Custom duration would need explicit start/end — skip for now
            return (false, "Custom duration not yet supported. Use predefined durations.", null);
        }

        // Calculate auction end time
        DateTime? auctionEnd = null;
        if (dto.Type == ItemType.Auction)
        {
            auctionEnd = dto.Duration switch
            {
                DurationOption.OneDay => DateTime.UtcNow.AddHours(24),
                DurationOption.ThreeDays => DateTime.UtcNow.AddDays(3),
                DurationOption.FiveDays => DateTime.UtcNow.AddDays(5),
                DurationOption.SevenDays => DateTime.UtcNow.AddDays(7),
                DurationOption.TenDays => DateTime.UtcNow.AddDays(10),
                DurationOption.ThirtyDays => DateTime.UtcNow.AddDays(30),
                _ => DateTime.UtcNow.AddDays(7)
            };
        }

        // Create item
        var item = new Item
        {
            Title = dto.Title.Trim(),
            Description = dto.Description,
            StartPrice = dto.StartPrice,
            BuyItNowPrice = dto.BuyItNowPrice,
            ReservePrice = dto.ReservePrice,
            BestOfferEnabled = dto.BestOfferEnabled,
            Type = dto.Type,
            Condition = dto.Condition,
            OwnerId = ownerId,
            CategoryId = dto.CategoryId,
            Duration = dto.Duration,
            AuctionStart = null, // starts immediately
            AuctionEnd = auctionEnd,
            CurrentHighestBid = 0,
            ShippingType = dto.ShippingType,
            ShippingCost = dto.FreeShipping ? 0 : (dto.ShippingCost > 0 ? dto.ShippingCost : 2.99m),
            FreeShipping = dto.FreeShipping,
            ReturnPolicy = dto.ReturnPolicy,
            ReturnDays = dto.ReturnDays,
            ShippingDetails = dto.ShippingDetails?.Trim(),
            Status = ItemStatus.Active
        };

        _db.Items.Add(item);
        await _db.SaveChangesAsync();

        // Handle image uploads
        if (dto.Images != null && dto.Images.Count > 0)
        {
            var uploadResults = await SaveImagesAsync(item.Id, dto.Images);
            if (!uploadResults.Any())
                return (false, "Failed to save images.", null);
        }

        var detail = await MapToDetailDtoAsync(item);
        return (true, null, detail);
    }

    public async Task<(bool Success, string? Error, ItemDetailDto? Data)> GetItemAsync(int itemId)
    {
        var item = await _db.Items
            .Include(i => i.Owner)
            .Include(i => i.Category)
            .Include(i => i.Images)
            .FirstOrDefaultAsync(i => i.Id == itemId);

        if (item is null)
            return (false, "Item not found.", null);

        return (true, null, await MapToDetailDtoAsync(item));
    }

    public async Task<(bool Success, string? Error, List<ItemSummaryDto> Data)> GetUserItemsAsync(int userId, string? status = null, int page = 1, int pageSize = 20)
    {
        var query = _db.Items
            .Include(i => i.Category)
            .Where(i => i.OwnerId == userId && i.Status != ItemStatus.Cancelled);

        if (!string.IsNullOrEmpty(status) && Enum.TryParse<ItemStatus>(status, ignoreCase: true, out var parsedStatus))
            query = query.Where(i => i.Status == parsedStatus);

        var totalCount = await query.CountAsync();
        var items = await query
            .OrderByDescending(i => i.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var result = items.Select(MapToSummaryDto).ToList();
        return (true, null, result);
    }

    public async Task<(bool Success, string? Error, ItemDetailDto? Data)> UpdateItemAsync(int itemId, int ownerId, UpdateItemDto dto)
    {
        var item = await _db.Items.FindAsync(itemId);
        if (item is null)
            return (false, "Item not found.", null);

        if (item.OwnerId != ownerId)
            return (false, "You do not own this item.", null);

        // Cannot update sold/cancelled items
        if (item.Status == ItemStatus.Sold || item.Status == ItemStatus.Cancelled)
            return (false, $"Cannot update a {item.Status.ToString().ToLowerInvariant()} item.", null);

        // Validate category if provided
        if (dto.CategoryId.HasValue)
        {
            var category = await _db.Categories.FindAsync(dto.CategoryId.Value);
            if (category is null)
                return (false, "Invalid category.", null);
        }

        // Apply updates
        if (dto.Title != null)
        {
            item.Title = dto.Title.Trim();
            if (item.Title.Length < 3 || item.Title.Length > 80)
                return (false, "Title must be between 3 and 80 characters.", null);
        }

        if (dto.Description != null)
            item.Description = dto.Description;

        if (dto.CategoryId.HasValue)
            item.CategoryId = dto.CategoryId.Value;

        if (dto.Condition.HasValue)
            item.Condition = dto.Condition.Value;

        // Pricing validation
        var newStartPrice = dto.StartPrice ?? item.StartPrice;
        if (newStartPrice <= 0)
            return (false, "Start price must be greater than 0.", null);

        if (dto.StartPrice.HasValue && dto.StartPrice.Value != item.StartPrice)
        {
            // Only allow price change if no bids placed yet
            if (item.CurrentHighestBid > 0)
                return (false, "Cannot change price after bids have been placed.", null);
            item.StartPrice = dto.StartPrice.Value;
            newStartPrice = dto.StartPrice.Value;
        }

        if (dto.BuyItNowPrice.HasValue)
        {
            if (dto.BuyItNowPrice.Value < newStartPrice)
                return (false, "Buy It Now price cannot be less than start price.", null);
            item.BuyItNowPrice = dto.BuyItNowPrice.Value;
        }

        if (dto.ReservePrice.HasValue)
        {
            if (dto.ReservePrice.Value < newStartPrice)
                return (false, "Reserve price cannot be less than start price.", null);
            item.ReservePrice = dto.ReservePrice;
        }

        if (dto.BestOfferEnabled.HasValue)
            item.BestOfferEnabled = dto.BestOfferEnabled.Value;

        if (dto.Duration.HasValue)
        {
            item.Duration = dto.Duration.Value;
            // Recalculate auction end if auction type
            if (item.Type == ItemType.Auction && item.AuctionEnd.HasValue)
            {
                item.AuctionEnd = dto.Duration.Value switch
                {
                    DurationOption.OneDay => item.AuctionStart?.AddHours(24),
                    DurationOption.ThreeDays => item.AuctionStart?.AddDays(3),
                    DurationOption.FiveDays => item.AuctionStart?.AddDays(5),
                    DurationOption.SevenDays => item.AuctionStart?.AddDays(7),
                    DurationOption.TenDays => item.AuctionStart?.AddDays(10),
                    DurationOption.ThirtyDays => item.AuctionStart?.AddDays(30),
                    _ => item.AuctionEnd
                };
            }
        }

        // Shipping & returns
        if (dto.ShippingType.HasValue)
            item.ShippingType = dto.ShippingType.Value;
        if (dto.ShippingCost.HasValue)
            item.ShippingCost = dto.FreeShipping == true ? 0 : dto.ShippingCost.Value;
        if (dto.FreeShipping.HasValue)
            item.FreeShipping = dto.FreeShipping.Value;
        if (dto.ReturnPolicy.HasValue)
            item.ReturnPolicy = dto.ReturnPolicy.Value;
        if (dto.ReturnDays.HasValue)
            item.ReturnDays = dto.ReturnDays.Value;
        if (dto.ShippingDetails != null)
            item.ShippingDetails = dto.ShippingDetails.Trim();

        // Status transitions
        if (dto.Status.HasValue)
        {
            var newStatus = dto.Status.Value;
            if (newStatus is ItemStatus.Sold or ItemStatus.Cancelled)
            {
                item.Status = newStatus;
            }
            else if (newStatus == ItemStatus.Active && item.Status != ItemStatus.Active)
            {
                return (false, "Cannot reactivate a sold or cancelled item.", null);
            }
            // else: already Active and staying Active — no change needed
        }

        // Handle image uploads
        if (dto.Images != null && dto.Images.Count > 0)
        {
            await SaveImagesAsync(item.Id, dto.Images);
        }

        // Handle image removals
        if (dto.RemoveImageIds != null && dto.RemoveImageIds.Any())
        {
            var images = await _db.ItemImages.Where(i => i.ItemId == item.Id && dto.RemoveImageIds.Contains(i.Id)).ToListAsync();
            foreach (var img in images)
            {
                // Delete physical file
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
            return (false, "Item not found.");

        if (item.OwnerId != ownerId)
            return (false, "You do not own this item.");

        // Delete associated images (physical files + DB records)
        var images = await _db.ItemImages.Where(i => i.ItemId == item.Id).ToListAsync();
        foreach (var img in images)
        {
            var physicalPath = Path.Combine(_env.WebRootPath, img.FilePath.TrimStart('/'));
            if (File.Exists(physicalPath))
                File.Delete(physicalPath);
        }

        // Cascade delete will handle ItemImages via OnDelete(Cascade)
        _db.Items.Remove(item);
        await _db.SaveChangesAsync();

        return (true, null);
    }

    public async Task<ImageUploadResultDto> UploadImageAsync(int itemId, int ownerId, IFormFile file, string altText = "", int? displayOrder = null)
    {
        // Validate ownership
        var item = await _db.Items.FirstOrDefaultAsync(i => i.Id == itemId && i.OwnerId == ownerId);
        if (item is null)
            throw new UnauthorizedAccessException("Item not found or you don't own it.");

        // Validate file
        if (file is null || file.Length == 0)
            throw new ArgumentException("No file provided.");

        if (file.Length > MaxFileSize)
            throw new ArgumentException($"File size exceeds {MaxFileSize / 1024 / 1024}MB limit.");

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext))
            throw new ArgumentException($"Invalid file type. Allowed: {string.Join(", ", AllowedExtensions)}");

        // Generate unique filename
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

        // Set primary image if it's the first one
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
            return (false, "Item not found.");

        var image = await _db.ItemImages.FirstOrDefaultAsync(i => i.Id == imageId && i.ItemId == itemId);
        if (image is null)
            return (false, "Image not found.");

        // Delete physical file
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
            .Include(c => c.SubCategories)
            .OrderBy(c => c.Name)
            .ToListAsync();

        // Build tree from flat list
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

        return roots;
    }

    public async Task<List<CategoryFlatDto>> GetAllCategoriesFlatAsync()
    {
        var all = await _db.Categories.ToListAsync();
        var catMap = all.ToDictionary(c => c.Id, c => c);
        return all.Select(c => new CategoryFlatDto
        {
            Id = c.Id,
            Name = c.Name,
            ParentName = c.ParentId.HasValue && catMap.TryGetValue(c.ParentId.Value, out var parent) ? parent.Name : null
        }).OrderBy(c => c.ParentName ?? c.Name).ToList();
    }

    public async Task<(bool Success, string? Error, ItemListDto Data)> SearchItemsAsync(
        string? query, int? categoryId, ItemType? type, ItemCondition? condition,
        decimal? minPrice, decimal? maxPrice, bool? bestOffer, string? sortBy,
        int page = 1, int pageSize = 20)
    {
        var queryable = _db.Items
            .Include(i => i.Category)
            .Where(i => i.Status == ItemStatus.Active);

        if (!string.IsNullOrWhiteSpace(query))
        {
            var q = query.ToLower();
            queryable = queryable.Where(i =>
                i.Title.ToLower().Contains(q) ||
                i.Description.ToLower().Contains(q));
        }

        if (categoryId.HasValue)
            queryable = queryable.Where(i => i.CategoryId == categoryId.Value);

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

        // Sorting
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

    // --- Helpers ---

    private async Task<List<string>> SaveImagesAsync(int itemId, IFormFileCollection files)
    {
        var savedPaths = new List<string>();
        var currentOrder = await _db.ItemImages.Where(i => i.ItemId == itemId).CountAsync();

        foreach (var file in files)
        {
            if (file.Length == 0 || file.Length > MaxFileSize)
                continue;

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!AllowedExtensions.Contains(ext))
                continue;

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
                AltText = Path.GetFileNameWithoutExtension(file.FileName),
                DisplayOrder = ++currentOrder
            };

            _db.ItemImages.Add(dbImage);
            savedPaths.Add(dbImage.FilePath);

            // Set primary image if it's the first one
            if (savedPaths.Count == 1)
            {
                var item = await _db.Items.FindAsync(itemId);
                if (item != null && string.IsNullOrEmpty(item.PrimaryImageUrl))
                {
                    item.PrimaryImageUrl = dbImage.FilePath;
                }
            }
        }

        if (savedPaths.Any())
            await _db.SaveChangesAsync();

        return savedPaths;
    }

    private async Task<ItemDetailDto> MapToDetailDtoAsync(Item item)
    {
        var bidHistory = await _db.Bids
            .Where(b => b.ItemId == item.Id)
            .OrderByDescending(b => b.PlacedAt)
            .Select(b => new BidHistoryDto
            {
                Id = b.Id,
                UserName = b.User != null ? b.User.DisplayName : "Unknown",
                Amount = b.Amount,
                PlacedAt = b.PlacedAt
            })
            .ToListAsync();

        return new ItemDetailDto
        {
            Id = item.Id,
            Title = item.Title,
            Description = item.Description,
            StartPrice = item.StartPrice,
            BuyItNowPrice = item.BuyItNowPrice,
            ReservePrice = item.ReservePrice,
            ReserveMet = item.ReserveMet,
            BestOfferEnabled = item.BestOfferEnabled,
            Type = item.Type,
            Condition = item.Condition,
            PrimaryImageUrl = item.PrimaryImageUrl,
            OwnerId = item.OwnerId,
            OwnerDisplayName = item.Owner?.DisplayName ?? "",
            CategoryId = item.CategoryId,
            CategoryName = item.Category?.Name ?? "Unknown",
            Duration = item.Duration,
            AuctionStart = item.AuctionStart,
            AuctionEnd = item.AuctionEnd,
            CurrentHighestBid = item.CurrentHighestBid,
            BidCount = bidHistory.Count,
            ShippingType = item.ShippingType,
            ShippingCost = item.ShippingCost,
            FreeShipping = item.FreeShipping,
            ReturnPolicy = item.ReturnPolicy,
            ReturnDays = item.ReturnDays,
            ShippingDetails = item.ShippingDetails,
            Status = item.Status,
            CreatedAt = item.CreatedAt,
            UpdatedAt = item.UpdatedAt,
            Images = item.Images.OrderBy(i => i.DisplayOrder).Select(img => new ItemImageDto
            {
                Id = img.Id,
                FileName = img.FileName,
                Url = img.FilePath,
                AltText = img.AltText,
                DisplayOrder = img.DisplayOrder
            }).ToList(),
            BidHistory = bidHistory
        };
    }

    private ItemSummaryDto MapToSummaryDto(Item item)
    {
        return new ItemSummaryDto
        {
            Id = item.Id,
            Title = item.Title,
            StartPrice = item.StartPrice,
            BuyItNowPrice = item.BuyItNowPrice,
            Type = item.Type,
            Condition = item.Condition,
            PrimaryImageUrl = item.PrimaryImageUrl,
            CategoryName = item.Category?.Name ?? "Unknown",
            CurrentHighestBid = item.CurrentHighestBid,
            BidCount = item.Bids.Count,
            AuctionEnd = item.AuctionEnd,
            Status = item.Status,
            CreatedAt = item.CreatedAt
        };
    }
}
