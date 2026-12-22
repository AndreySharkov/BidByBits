using BidByBits.Data;
using BidByBits.Data.Models;

namespace BidByBits.Services.Seeding;

public static class CategorySeeder
{
    public static async Task SeedCategoriesAsync(ApplicationDbContext db)
    {
        if (db.Categories.Any()) return;

        var categories = new[]
        {
            // Electronics
            ("Electronics", null),
            ("Cameras & Photo", "Electronics"),
            ("Cell Phones & Accessories", "Electronics"),
            ("Computers/Tablets & Networking", "Electronics"),
            ("Video Games & Consoles", "Electronics"),
            ("Audio & Home Theater", "Electronics"),

            // Collectibles
            ("Collectibles", null),
            ("Antiques", "Collectibles"),
            ("Art", "Collectibles"),
            ("Coins & Paper Money", "Collectibles"),
            ("Comic Books", "Collectibles"),
            ("Memorabilia", "Collectibles"),
            ("Sport Cards", "Collectibles"),

            // Fashion
            ("Fashion", null),
            ("Women's Clothing", "Fashion"),
            ("Men's Clothing", "Fashion"),
            ("Watches & Jewelry", "Fashion"),
            ("Shoes", "Fashion"),
            ("Handbags & Accessories", "Fashion"),

            // Home & Garden
            ("Home & Garden", null),
            ("Furniture", "Home & Garden"),
            ("Kitchen & Dining", "Home & Garden"),
            ("Home Decor", "Home & Garden"),
            ("Garden & Patio", "Home & Garden"),

            // Sports
            ("Sporting Goods", null),
            ("Cycling", "Sporting Goods"),
            ("Fitness & Training", "Sporting Goods"),
            ("Hunting & Fishing", "Sporting Goods"),

            // Motors
            ("Motors", null),
            ("Parts & Accessories", "Motors"),
            ("Cars & Trucks", "Motors"),

            // Books & Media
            ("Books & Magazines", null),
            ("Movies & TV", "Books & Magazines"),
            ("Music", "Books & Magazines"),

            // Toys & Hobbies
            ("Toys & Hobbies", null),
            ("Action Figures", "Toys & Hobbies"),
            ("Building Toys", "Toys & Hobbies"),
            ("Model Building Kits", "Toys & Hobbies"),
        };

        var categoryMap = new Dictionary<string, int>();

        foreach (var (name, parentId) in categories)
        {
            var cat = new Category { Name = name, ParentId = null };
            if (parentId != null && categoryMap.TryGetValue(parentId, out var parentCategoryId))
                cat.ParentId = parentCategoryId;

            db.Categories.Add(cat);
            await db.SaveChangesAsync();
            categoryMap[name] = cat.Id;
        }
    }
}
