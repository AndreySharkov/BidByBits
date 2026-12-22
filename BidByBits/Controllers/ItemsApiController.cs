using BidByBits.Data.Models;
using BidByBits.Data.Models.Dtos;
using BidByBits.Data.Resources;
using BidByBits.Services.Items;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace BidByBits.Controllers;

[ApiController]
[Route("api/items")]
public class ItemsApiController : ControllerBase
{
    private readonly IItemService _itemService;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public ItemsApiController(IItemService itemService, IStringLocalizer<SharedResource> localizer)
    {
        _itemService = itemService;
        _localizer = localizer;
    }

    // GET: /api/items - Browse/search all active items
    [HttpGet]
    public async Task<IActionResult> GetItems(
        [FromQuery] string? q,
        [FromQuery] int? categoryId,
        [FromQuery] string? type,
        [FromQuery] string? condition,
        [FromQuery] decimal? minPrice,
        [FromQuery] decimal? maxPrice,
        [FromQuery] bool? bestOffer,
        [FromQuery] string? sortBy = "newest",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        ItemType? itemType = null;
        if (!string.IsNullOrEmpty(type))
            itemType = Enum.TryParse<ItemType>(type, true, out var parsed) ? parsed : null;

        ItemCondition? itemCondition = null;
        if (!string.IsNullOrEmpty(condition))
            itemCondition = Enum.TryParse<ItemCondition>(condition, true, out var parsed) ? parsed : null;

        var (success, error, data) = await _itemService.SearchItemsAsync(
            q, categoryId, itemType, itemCondition, minPrice, maxPrice, bestOffer, sortBy, page, pageSize);

        if (!success)
            return BadRequest(new { error });

        return Ok(data);
    }

    // GET: /api/items/categories
    [HttpGet("categories")]
    public async Task<IActionResult> GetCategories()
    {
        var categories = await _itemService.GetAllCategoriesFlatAsync();
        return Ok(categories);
    }

    // GET: /api/items/suggest-category?q=<product title>
    // Returns the best-matching category for a product title (204 when
    // nothing matches); used by the Create page to auto-fill the category.
    [HttpGet("suggest-category")]
    public async Task<IActionResult> SuggestCategory([FromQuery] string? q)
    {
        var suggestion = await _itemService.SuggestCategoryAsync(q);
        return Ok(suggestion);
    }

    // GET: /api/items/{id}
    [HttpGet("{id}")]
    public async Task<IActionResult> GetItem(int id)
    {
        var (success, error, data) = await _itemService.GetItemAsync(id);
        if (!success)
            return NotFound(new { error });

        return Ok(data);
    }

    // GET: /api/items/user/{userId}
    [HttpGet("user/{userId}")]
    public async Task<IActionResult> GetUserItems(int userId, [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        // Only the owner may list their own items through this endpoint;
        // other users' listings (including drafts/sold) stay private.
        var userIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var currentUserId))
            return Unauthorized(new { error = _localizer["Api_Unauthorized"] });
        if (currentUserId != userId)
            return Forbid();

        var (success, error, data) = await _itemService.GetUserItemsAsync(userId, status, page, pageSize);
        if (!success)
            return BadRequest(new { error });

        return Ok(data);
    }

    // POST: /api/items
    [HttpPost]
    [Authorize]
    public async Task<IActionResult> CreateItem([FromForm] CreateItemDto dto)
    {
        var userIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userIdStr))
            return Unauthorized(new { error = _localizer["Api_Unauthorized"] });

        var userId = int.Parse(userIdStr);
        dto.Images = Request.Form.Files;

        var (success, error, data) = await _itemService.CreateItemAsync(userId, dto);
        if (!success)
            return BadRequest(new { error });

        return CreatedAtAction(nameof(GetItem), new { id = data!.Id }, data);
    }

    // PUT: /api/items/{id}
    [HttpPut("{id}")]
    [Authorize]
    public async Task<IActionResult> UpdateItem(int id, [FromForm] UpdateItemDto dto)
    {
        var userIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userIdStr))
            return Unauthorized(new { error = _localizer["Api_Unauthorized"] });

        var userId = int.Parse(userIdStr);

        var (success, error, data) = await _itemService.UpdateItemAsync(id, userId, dto);
        if (!success)
            return BadRequest(new { error });

        return Ok(data);
    }

    // DELETE: /api/items/{id}
    [HttpDelete("{id}")]
    [Authorize]
    public async Task<IActionResult> DeleteItem(int id)
    {
        var userIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userIdStr))
            return Unauthorized(new { error = _localizer["Api_Unauthorized"] });

        var userId = int.Parse(userIdStr);

        var (success, error) = await _itemService.DeleteItemAsync(id, userId);
        if (!success)
        {
            // Compare against the localized messages so the status-code
            // mapping stays correct regardless of the UI language.
            if (error == _localizer["Err_ItemNotFound"])
                return NotFound(new { error });
            if (error == _localizer["Err_ItemHasOrders"])
                return BadRequest(new { error });
            return StatusCode(403, new { error });
        }

        return Ok(new { message = _localizer["Msg_ItemDeleted"] });
    }
}
