using BidByBits.Data.Models;
using BidByBits.Data.Models.Dtos;
using Microsoft.AspNetCore.Http;

namespace BidByBits.Services.Items;

public interface IItemService
{
    Task<(bool Success, string? Error, ItemDetailDto? Data)> CreateItemAsync(int ownerId, CreateItemDto dto);
    Task<(bool Success, string? Error, ItemDetailDto? Data)> GetItemAsync(int itemId);
    Task<(bool Success, string? Error, ItemListDto Data)> GetUserItemsAsync(int userId, string? status = null, int page = 1, int pageSize = 20);
    Task<(bool Success, string? Error, ItemDetailDto? Data)> UpdateItemAsync(int itemId, int ownerId, UpdateItemDto dto);
    Task<(bool Success, string? Error)> DeleteItemAsync(int itemId, int ownerId);
    Task<ImageUploadResultDto> UploadImageAsync(int itemId, int ownerId, IFormFile file, string altText = "", int? displayOrder = null);
    Task<(bool Success, string? Error)> RemoveImageAsync(int imageId, int itemId, int ownerId);
    Task<List<CategoryTreeDto>> GetCategoryTreeAsync();
    Task<List<CategoryFlatDto>> GetAllCategoriesFlatAsync();
    Task<CategorySuggestDto?> SuggestCategoryAsync(string? title);
    Task<HomeHighlightsDto> GetHomeHighlightsAsync();
    Task<(bool Success, string? Error, ItemListDto Data)> SearchItemsAsync(string? query, int? categoryId, ItemType? type, ItemCondition? condition, decimal? minPrice, decimal? maxPrice, bool? bestOffer, string? sortBy, int page = 1, int pageSize = 20);
}
