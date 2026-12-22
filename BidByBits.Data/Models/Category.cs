namespace BidByBits.Data.Models;

public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int? ParentId { get; set; }

    /// <summary>
    /// Comma-separated lowercase keywords used by the automatic category
    /// suggestion (product title → category). Seeded per category; matched
    /// as phrases or whole words against the title in ItemService.
    /// </summary>
    public string? Keywords { get; set; }

    // Navigation
    public Category? Parent { get; set; }
    public ICollection<Category> SubCategories { get; set; } = new List<Category>();
    public ICollection<Item> Items { get; set; } = new List<Item>();
}
