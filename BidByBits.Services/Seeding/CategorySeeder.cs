using BidByBits.Data;
using BidByBits.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace BidByBits.Services.Seeding;

/// <summary>
/// Seeds the three-tier category taxonomy (root → subcategory → sub-subcategory).
///
/// Idempotent upsert: categories are matched on (Name, ParentId), so an
/// existing database keeps its category IDs — items referencing them stay
/// linked — while missing branches are inserted and keywords are refreshed.
/// Categories that exist in the database but not in the spec are left alone
/// (deleting them could orphan item rows); they keep rendering in the
/// category dropdowns alongside the spec taxonomy.
///
/// Keywords feed the automatic category suggestion (ItemService.
/// SuggestCategoryAsync): product title in, category out.
/// </summary>
public static class CategorySeeder
{
    public static async Task SeedCategoriesAsync(ApplicationDbContext db)
    {
        var spec = GetCategorySpec();

        var existing = await db.Categories.ToListAsync();
        // Existing categories by (Name, ParentId); first wins if the database
        // ever contains duplicates.
        var byNameParent = existing
            .GroupBy(c => (c.Name, c.ParentId))
            .ToDictionary(g => g.Key, g => g.First());
        // Name → Id for resolving spec parents (names are globally unique by
        // design; existing rows seed this map, new rows extend it).
        var idByName = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var cat in existing.OrderBy(c => c.Id))
            idByName.TryAdd(cat.Name, cat.Id);

        foreach (var (name, parentName, keywords) in spec)
        {
            int? parentId = null;
            if (parentName is not null)
            {
                if (!idByName.TryGetValue(parentName, out var resolvedParentId))
                    throw new InvalidOperationException(
                        $"Category spec error: '{name}' references unknown parent '{parentName}'.");
                parentId = resolvedParentId;
            }

            var key = (name, parentId);
            if (byNameParent.TryGetValue(key, out var existingCategory))
            {
                // Keep the row (and its Id); refresh the suggestion keywords.
                if (existingCategory.Keywords != keywords)
                    existingCategory.Keywords = keywords;
                idByName.TryAdd(name, existingCategory.Id);
            }
            else
            {
                var category = new Category { Name = name, ParentId = parentId, Keywords = keywords };
                db.Categories.Add(category);
                await db.SaveChangesAsync(); // assign the Id before children resolve it
                byNameParent[key] = category;
                idByName[name] = category.Id;
            }
        }

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// The full taxonomy, ordered roots → subcategories → sub-subcategories so
    /// every parent resolves before its children. Keywords are lowercase,
    /// comma-separated; multi-word phrases match as title substrings.
    /// </summary>
    private static List<(string Name, string? Parent, string Keywords)> GetCategorySpec() => new()
    {
        // ===== Electronics =====
        ("Electronics", null, "electronics, electronic, gadget, gadgets, tech, device"),
        ("Cameras & Photo", "Electronics", "camera, cameras, photography, photo, polaroid, gopro"),
        ("DSLR & Mirrorless Cameras", "Cameras & Photo", "dslr, mirrorless, canon, nikon, fujifilm, olympus, pentax, sony alpha"),
        ("Lenses & Filters", "Cameras & Photo", "lens, lenses, telephoto, zoom lens, wide angle lens, camera filter, uv filter"),
        ("Point & Shoot Cameras", "Cameras & Photo", "point and shoot, compact camera, instant camera, instax"),
        ("Cell Phones & Accessories", "Electronics", "phone, phones, mobile, cellphone, cell phone, smartphone"),
        ("Smartphones", "Cell Phones & Accessories", "iphone, smartphones, galaxy, xiaomi, oneplus, huawei, motorola"),
        ("Smartwatches & Wearables", "Cell Phones & Accessories", "smartwatch, apple watch, galaxy watch, fitbit, wearable, fitness tracker"),
        ("Phone Cases & Chargers", "Cell Phones & Accessories", "phone case, phone cases, charger, chargers, power bank, charging cable, wireless charger"),
        ("Computers/Tablets & Networking", "Electronics", "computer, computers, pc, laptops, tablets, networking, router"),
        ("Laptops", "Computers/Tablets & Networking", "laptop, laptops, macbook, ultrabook, notebook computer"),
        ("Desktop Computers", "Computers/Tablets & Networking", "desktop, desktops, desktop computer, imac, gaming pc"),
        ("Tablets", "Computers/Tablets & Networking", "tablet, tablets, ipad"),
        ("Monitors", "Computers/Tablets & Networking", "monitor, monitors, computer display, curved monitor, computer screen"),
        ("Video Games & Consoles", "Electronics", "video game, video games, console, consoles, playstation, xbox, nintendo, gaming"),
        ("Game Consoles", "Video Games & Consoles", "game console, game consoles, playstation 5, ps5, ps4, xbox series, nintendo switch, sega"),
        ("Video Games", "Video Games & Consoles", "video game, video games, game disc, game cartridge, game software"),
        ("Retro Gaming", "Video Games & Consoles", "retro gaming, arcade, retro console, classic games, retro games"),
        ("Audio & Home Theater", "Electronics", "audio, speaker, speakers, headphone, headphones, home theater, hifi, stereo, sound"),
        ("Headphones", "Audio & Home Theater", "headphones, earbuds, airpods, earphones, in-ear, bose, sennheiser"),
        ("Speakers", "Audio & Home Theater", "speaker, speakers, bluetooth speaker, jbl, portable speaker, smart speaker"),
        ("Home Theater Systems", "Audio & Home Theater", "home theater, surround sound, soundbar, av receiver, home cinema, projector"),

        // ===== Collectibles =====
        ("Collectibles", null, "collectible, collectibles, rare, collectable"),
        ("Antiques", "Collectibles", "antique, antiques, vintage, estate"),
        ("Antique Furniture", "Antiques", "antique furniture, vintage furniture, mid century furniture, antique chair"),
        ("Antique Jewelry", "Antiques", "antique jewelry, vintage jewelry, estate jewelry"),
        ("Antique Porcelain & Glass", "Antiques", "porcelain, antique glass, antique china, royal delft, waterford"),
        ("Art", "Collectibles", "art, artwork, painting, artist, gallery"),
        ("Paintings", "Art", "painting, paintings, oil on canvas, portrait, acrylic painting"),
        ("Sculptures", "Art", "sculpture, sculptures, statue, statues, bronze statue"),
        ("Prints & Posters", "Art", "print, prints, poster, posters, lithograph, art print"),
        ("Coins & Paper Money", "Collectibles", "coin, coins, banknote, numismatic, currency, bullion"),
        ("Gold & Silver Coins", "Coins & Paper Money", "gold coin, silver coin, bullion, gold bar, silver bar"),
        ("Banknotes & Paper Money", "Coins & Paper Money", "banknote, banknotes, paper money, bank note, rare bills"),
        ("Ancient Coins", "Coins & Paper Money", "ancient coin, ancient coins, roman coin, greek coin, ancient currency"),
        ("Comic Books", "Collectibles", "comic, comics, comic book"),
        ("Single Issues", "Comic Books", "single issue, comic single, variant cover, key issue"),
        ("Graphic Novels", "Comic Books", "graphic novel, graphic novels"),
        ("Trade Paperbacks", "Comic Books", "trade paperback, trade paperbacks, tpb, collected edition"),
        ("Memorabilia", "Collectibles", "memorabilia, autographed, signed, prop replica"),
        ("Music Memorabilia", "Memorabilia", "music memorabilia, concert poster, tour poster, guitar pick"),
        ("Movie & TV Memorabilia", "Memorabilia", "movie memorabilia, film prop, tv prop, costume, screen used"),
        ("Autographed Items", "Memorabilia", "autograph, autographed, signed, signature, signed jersey"),
        ("Sport Cards", "Collectibles", "trading card, trading cards, sports card, sports cards"),
        ("Vintage Sports Cards", "Sport Cards", "vintage cards, vintage sports cards, old sports cards"),
        ("Modern Sports Cards", "Sport Cards", "modern sports cards, topps, panini, licensed cards"),
        ("Sealed Boxes & Packs", "Sport Cards", "sealed box, sealed pack, card packs, wax pack, unopened cards"),

        // ===== Fashion =====
        ("Fashion", null, "fashion, clothing, apparel, wearable, style"),
        ("Women's Clothing", "Fashion", "women, ladies, women's clothing, womens"),
        ("Dresses", "Women's Clothing", "dress, dresses, gown, evening gown, maxi dress"),
        ("Tops & Blouses", "Women's Clothing", "top, tops, blouse, blouses, tunic"),
        ("Skirts", "Women's Clothing", "skirt, skirts, pencil skirt, pleated skirt"),
        ("Men's Clothing", "Fashion", "men, mens, men's clothing, gents"),
        ("Shirts", "Men's Clothing", "shirt, shirts, dress shirt, flannel shirt"),
        ("Suits & Blazers", "Men's Clothing", "suit, suits, blazer, blazers, tuxedo"),
        ("T-Shirts & Polos", "Men's Clothing", "t-shirt, t-shirts, tshirt, polo, polos"),
        ("Watches & Jewelry", "Fashion", "watch, watches, jewelry, jewellery, necklace, bracelet"),
        ("Men's Watches", "Watches & Jewelry", "mens watch, men's watch, chronograph, diver watch"),
        ("Women's Watches", "Watches & Jewelry", "ladies watch, womens watch, women's watch"),
        ("Fine Jewelry", "Watches & Jewelry", "diamond, diamonds, gold jewelry, platinum, gemstone, wedding ring"),
        ("Shoes", "Fashion", "shoe, shoes, sneaker, sneakers, boot, boots, footwear"),
        ("Sneakers", "Shoes", "sneakers, trainers, jordan, nike, adidas, running shoes"),
        ("Boots", "Shoes", "boot, boots, chelsea boots, combat boots, ankle boots"),
        ("Sandals", "Shoes", "sandal, sandals, flip flops, slides"),
        ("Handbags & Accessories", "Fashion", "handbag, handbags, purse, wallets, accessory, accessories"),
        ("Handbags", "Handbags & Accessories", "handbag, handbags, purses, tote bag, shoulder bag, clutch"),
        ("Wallets", "Handbags & Accessories", "wallet, wallets, card holder, bifold, coin purse"),
        ("Sunglasses", "Handbags & Accessories", "sunglasses, ray-ban, aviator sunglasses, shades"),

        // ===== Home & Garden =====
        ("Home & Garden", null, "home, garden, household, homeware"),
        ("Furniture", "Home & Garden", "furniture, sofa, couch, chair, desk, table"),
        ("Sofas & Sectionals", "Furniture", "sofa, sofas, couch, sectional, loveseat"),
        ("Tables & Desks", "Furniture", "table, tables, desk, desks, coffee table, office desk"),
        ("Beds & Nightstands", "Furniture", "bed, beds, nightstand, headboard, dresser"),
        ("Kitchen & Dining", "Home & Garden", "kitchen, cookware, dining, dinnerware, pots, pans"),
        ("Cookware & Bakeware", "Kitchen & Dining", "cookware, pots, pans, baking tray, dutch oven, frying pan"),
        ("Dinnerware & Serveware", "Kitchen & Dining", "dinnerware, plates, dishes, serving bowl, platter"),
        ("Kitchen Tools & Gadgets", "Kitchen & Dining", "kitchen gadgets, whisk, spatula, kitchen tools, peeler"),
        ("Home Decor", "Home & Garden", "decor, decoration, decorations, vase, mirror, candle"),
        ("Wall Art", "Home Decor", "wall art, wall decor, framed art, canvas wall"),
        ("Mirrors", "Home Decor", "mirror, mirrors, wall mirror, decorative mirror"),
        ("Candles & Holders", "Home Decor", "candle, candles, candle holder, tealight, votive"),
        ("Garden & Patio", "Home & Garden", "garden, patio, lawn, planter, outdoor, barbecue"),
        ("Garden Tools", "Garden & Patio", "garden tools, rake, shovel, pruning shears, spade"),
        ("Outdoor Furniture", "Garden & Patio", "outdoor furniture, patio furniture, garden lounge, patio set"),
        ("Planters & Garden Decor", "Garden & Patio", "planter, planters, flower pots, garden decor, bird bath"),

        // ===== Sporting Goods =====
        ("Sporting Goods", null, "sport, sports, athletic, outdoor, exercise"),
        ("Cycling", "Sporting Goods", "bike, bikes, bicycle, cycling, cyclist"),
        ("Road Bikes", "Cycling", "road bike, road bikes, gravel bike, carbon road bike"),
        ("Mountain Bikes", "Cycling", "mountain bike, mountain bikes, mtb, downhill bike"),
        ("Cycling Accessories", "Cycling", "bike helmet, bike lights, cycling accessories, bike lock, cycling jersey"),
        ("Fitness & Training", "Sporting Goods", "fitness, gym, workout, training, yoga, exercise"),
        ("Strength Training Equipment", "Fitness & Training", "dumbbell, dumbbells, barbell, kettlebell, weight plates"),
        ("Cardio Equipment", "Fitness & Training", "treadmill, rowing machine, elliptical, exercise bike, cardio"),
        ("Yoga & Pilates", "Fitness & Training", "yoga, pilates, yoga mat, resistance bands, yoga block"),
        ("Hunting & Fishing", "Sporting Goods", "hunting, fishing, tackle, fish, hunt"),
        ("Fishing Rods & Reels", "Hunting & Fishing", "fishing rod, fishing reel, rod and reel, spinning reel, fly rod"),
        ("Scopes & Optics", "Hunting & Fishing", "scope, scopes, binoculars, rifle scope, spotting scope"),

        // ===== Motors =====
        ("Motors", null, "auto, automotive, vehicle, motors, motor"),
        ("Parts & Accessories", "Motors", "car part, car parts, spoiler, bumper, car accessory"),
        ("Car Electronics", "Parts & Accessories", "car stereo, dash cam, car electronics, car amplifier"),
        ("Interior Accessories", "Parts & Accessories", "seat covers, floor mats, steering wheel cover, car interior"),
        ("Car Care", "Parts & Accessories", "detailing, car wax, car polish, car shampoo"),
        ("Cars & Trucks", "Motors", "car, cars, truck, trucks, suv, sedan, vehicle"),
        ("Sedans", "Cars & Trucks", "sedan, sedans, saloon car"),
        ("SUVs", "Cars & Trucks", "suv, suvs, crossover, 4x4"),
        ("Pickup Trucks", "Cars & Trucks", "pickup truck, pickup trucks, flatbed"),
        ("Classic Cars", "Cars & Trucks", "classic car, vintage car, muscle car, sports car"),

        // ===== Books & Magazines =====
        ("Books & Magazines", null, "book, books, magazine, magazines, reading"),
        ("Fiction & Literature", "Books & Magazines", "fiction, novel, novels, literature, story"),
        ("Crime & Thriller", "Fiction & Literature", "thriller, crime novel, mystery, detective fiction"),
        ("Science Fiction & Fantasy", "Fiction & Literature", "science fiction, sci-fi, fantasy, dystopian, space opera"),
        ("Classic Literature", "Fiction & Literature", "classic literature, poetry, shakespeare, classics"),
        ("Non-Fiction", "Books & Magazines", "biography, biographies, memoir, nonfiction, history"),
        ("Biographies & Memoirs", "Non-Fiction", "biography, biographies, memoir, memoirs, autobiography"),
        ("History & Politics", "Non-Fiction", "history, politics, political, war history"),
        ("Movies & TV", "Books & Magazines", "movie, movies, film, films, tv, series"),
        ("Blu-ray & DVD", "Movies & TV", "blu-ray, bluray, dvd, dvds, movie disc"),
        ("4K Ultra HD", "Movies & TV", "4k, 4k uhd, ultra hd, 4k blu-ray"),
        ("Box Sets", "Movies & TV", "box set, box sets, complete collection"),
        ("Music", "Books & Magazines", "music, vinyl, album, cds, band"),
        ("Vinyl Records", "Music", "vinyl, lps, record albums, lp record, 33 rpm"),
        ("CDs", "Music", "cd, cds, compact disc, album cd"),
        ("Sheet Music", "Music", "sheet music, songbook, piano sheet"),

        // ===== Toys & Hobbies =====
        ("Toys & Hobbies", null, "toy, toys, hobby, hobbies, kids"),
        ("Action Figures", "Toys & Hobbies", "action figure, action figures, figures, superhero"),
        ("Superhero Figures", "Action Figures", "superhero, marvel, batman, spiderman, superhero figures"),
        ("Anime & Manga Figures", "Action Figures", "anime figure, anime figures, manga, figurine, nendoroid"),
        ("Vintage Action Figures", "Action Figures", "vintage figures, retro action figures, vintage action figures"),
        ("Building Toys", "Toys & Hobbies", "building, blocks, bricks, construction toys"),
        ("Building Block Sets", "Building Toys", "building blocks, bricks, lego, construction blocks, block set"),
        ("Wooden Building Toys", "Building Toys", "wooden toys, wooden blocks, wood building"),
        ("Model Building Kits", "Toys & Hobbies", "model kit, model kits, models, diecast, scale model"),
        ("Plastic Model Kits", "Model Building Kits", "model kits, plastic model, scale model, model kit"),
        ("Die-Cast Vehicles", "Model Building Kits", "diecast, die-cast, hot wheels, matchbox, die cast cars"),
        ("Model Trains", "Model Building Kits", "model train, model trains, train set, model railway"),
    };
}