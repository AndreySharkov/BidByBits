using BidByBits.Data;
using BidByBits.Data.Models;
using BidByBits.Services.Bids;
using BidByBits.Services.Items;
using BidByBits.Services.Orders;
using BidByBits.Services.Seeding;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Net;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BidByBits.Tests;

/// <summary>
/// WebApplicationFactory that uses a temp-file SQLite database, applies migrations on startup,
/// then seeds categories so integration tests have a realistic environment.
/// </summary>
public class BidByBitsWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _dbPath;

    public BidByBitsWebApplicationFactory()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"bidbybits_test_{Guid.NewGuid():N}.db");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // The app reads the JWT secret from configuration at startup and fails
        // fast outside Development. WebApplicationOptions in Program.cs bypasses
        // UseEnvironment, so set the environment variable directly for tests.
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");

        // Razor views resolve relative to the content root. Under WebApplicationFactory
        // the default root is the test project's bin directory, which has no Views/
        // folder — point it at the web project so page rendering matches `dotnet run`.
        // The app passes explicit WebApplicationOptions, so builder.UseContentRoot alone
        // is bypassed; the ASPNETCORE_CONTENTROOT env var is read by host configuration.
        var appProjectDir = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "BidByBits"));
        Environment.SetEnvironmentVariable("ASPNETCORE_CONTENTROOT", appProjectDir);
        builder.UseContentRoot(appProjectDir);

        builder.ConfigureServices(services =>
        {
            // Compiled-view discovery is unreliable under WebApplicationFactory
            // (the app's WebApplicationOptions confuse part scanning), so compile
            // Razor views from disk at runtime — same files `dotnet run` serves.
            services.AddControllersWithViews()
                .AddRazorRuntimeCompilation();

            // Replace DbContext with test database
            var descriptor = services.SingleOrDefault(d =>
                d.ServiceType == typeof(DbContextOptions<ApplicationDbContext>));
            if (descriptor != null)
                services.Remove(descriptor);

            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlite($"Data Source={_dbPath}"));

            // Ensure API controllers are discovered from the main project assembly
            var partManager = services.FirstOrDefault(d =>
                d.ServiceType == typeof(ApplicationPartManager));
            if (partManager != null)
            {
                var tempProvider = services.BuildServiceProvider();
                var pm = tempProvider.GetService<ApplicationPartManager>();
                if (pm != null)
                {
                    var mainAssembly = typeof(Program).Assembly;
                    if (!pm.ApplicationParts.Any(p => p is Microsoft.AspNetCore.Mvc.ApplicationParts.AssemblyPart ap && ap.Assembly == mainAssembly))
                    {
                        pm.ApplicationParts.Add(new Microsoft.AspNetCore.Mvc.ApplicationParts.AssemblyPart(mainAssembly));
                    }
                }
                tempProvider.Dispose();
            }
        });
    }

    public async Task InitializeAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        // Use EnsureCreated for test databases - simpler and avoids migration PRAGMA issues
        await db.Database.EnsureCreatedAsync();

        // Seed categories
        await CategorySeeder.SeedCategoriesAsync(db);
    }

    public Task DisposeAsync()
    {
        if (File.Exists(_dbPath))
            File.Delete(_dbPath);
        return Task.CompletedTask;
    }
}

public class BidByBitsIntegrationTests : IClassFixture<BidByBitsWebApplicationFactory>, IAsyncLifetime
{
    private readonly HttpClient _client;
    private readonly BidByBitsWebApplicationFactory _factory;
    private readonly string _testEmail;
    private string _token = string.Empty;
    private int _userId = 0;

    public BidByBitsIntegrationTests(BidByBitsWebApplicationFactory factory)
    {
        _factory = factory;
        _testEmail = $"test_{Guid.NewGuid():N}@example.com";
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    /// <summary>
    /// Ensures a test user exists and returns a valid auth token.
    /// Creates user if needed, logs in, and caches the token/userId.
    /// </summary>
    private async Task EnsureAuthenticatedAsync()
    {
        if (!string.IsNullOrEmpty(_token) && _userId > 0)
            return;

        // Try to login first (user may have been created by a previous test)
        var payload = new { Email = _testEmail, Password = "TestPass1234" };
        var response = await _client.PostAsync("/api/auth/login", new StringContent(
            JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"));

        if (response.StatusCode == HttpStatusCode.OK)
        {
            var json = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
            _token = json!["token"]!.ToString();
            _userId = int.Parse(json["userId"]!.ToString());
            return;
        }

        // User doesn't exist, register first
        var registerPayload = new { DisplayName = "Test User", Email = _testEmail, Password = "TestPass1234", Role = "Seller" };
        var regResponse = await _client.PostAsync("/api/auth/register", new StringContent(
            JsonSerializer.Serialize(registerPayload), Encoding.UTF8, "application/json"));

        if (regResponse.StatusCode == HttpStatusCode.OK)
        {
            var json = await regResponse.Content.ReadFromJsonAsync<Dictionary<string, object>>();
            _token = json!["token"]!.ToString();
            _userId = int.Parse(json["userId"]!.ToString());
        }
        else
        {
            // If registration also fails (duplicate), try login
            var loginResponse = await _client.PostAsync("/api/auth/login", new StringContent(
                JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"));
            if (loginResponse.StatusCode == HttpStatusCode.OK)
            {
                var json = await loginResponse.Content.ReadFromJsonAsync<Dictionary<string, object>>();
                _token = json!["token"]!.ToString();
                _userId = int.Parse(json["userId"]!.ToString());
            }
        }
    }

    public Task InitializeAsync() => Task.CompletedTask;
    public Task DisposeAsync() => Task.CompletedTask;

    #region Auth Tests

    [Fact]
    public async Task RegisterSeller_Returns200AndToken()
    {
        var payload = new { DisplayName = "Test Seller", Email = _testEmail, Password = "TestPass1234", Role = "Seller" };
        var response = await _client.PostAsync("/api/auth/register", new StringContent(
            JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        json.Should().ContainKey("token");
        _token = json!["token"]!.ToString();
        _userId = int.Parse(json["userId"]!.ToString());
    }

    [Fact]
    public async Task LoginSeller_Returns200AndToken()
    {
        await EnsureAuthenticatedAsync();
        _token.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task RegisterDuplicateEmail_Returns400()
    {
        // First ensure user exists
        await EnsureAuthenticatedAsync();
        
        var payload = new { DisplayName = "Dup", Email = _testEmail, Password = "TestPass1234", Role = "Buyer" };
        var response = await _client.PostAsync("/api/auth/register", new StringContent(
            JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task LoginWrongPassword_Returns401()
    {
        // First ensure user exists
        await EnsureAuthenticatedAsync();
        
        var payload = new { Email = _testEmail, Password = "WrongPass123" };
        var response = await _client.PostAsync("/api/auth/login", new StringContent(
            JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task LoginNonexistentUser_Returns401()
    {
        var payload = new { Email = "nonexistent@example.com", Password = "TestPass1234" };
        var response = await _client.PostAsync("/api/auth/login", new StringContent(
            JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    #endregion

    #region Categories Tests

    [Fact]
    public async Task GetCategories_Returns200AndList()
    {
        var response = await _client.GetAsync("/api/items/categories");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var categories = await response.Content.ReadFromJsonAsync<List<object>>();
        categories.Should().NotBeNull().And.NotBeEmpty();
    }

    #endregion

    #region Item Creation Tests

    [Fact]
    public async Task CreateAuctionItem_Returns201AndCorrectType()
    {
        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("Title", "Vintage Camera Auction"),
            new KeyValuePair<string, string>("Description", "Beautiful vintage camera"),
            new KeyValuePair<string, string>("CategoryId", "1"),
            new KeyValuePair<string, string>("Type", "Auction"),
            new KeyValuePair<string, string>("Condition", "Used"),
            new KeyValuePair<string, string>("StartPrice", "25.00"),
            new KeyValuePair<string, string>("BuyItNowPrice", "100.00"),
            new KeyValuePair<string, string>("BestOfferEnabled", "true"),
            new KeyValuePair<string, string>("ShippingType", "FlatRate"),
            new KeyValuePair<string, string>("ShippingCost", "5.99"),
            new KeyValuePair<string, string>("ReturnPolicy", "MoneyBack"),
            new KeyValuePair<string, string>("ReturnDays", "30")
        });

        await EnsureAuthenticatedAsync();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        var response = await _client.PostAsync("/api/items", content);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var json = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        json.Should().ContainKey("id");
        json["type"].ToString().Should().Be("0"); // 0 = Auction
    }

    [Fact]
    public async Task CreateFixedPriceItem_Returns201AndCorrectType()
    {
        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("Title", "Fixed Price Vintage Watch"),
            new KeyValuePair<string, string>("Description", "A nice vintage watch"),
            new KeyValuePair<string, string>("CategoryId", "1"),
            new KeyValuePair<string, string>("Type", "FixedPrice"),
            new KeyValuePair<string, string>("Condition", "New"),
            new KeyValuePair<string, string>("StartPrice", "49.99"),
            new KeyValuePair<string, string>("ShippingType", "Free"),
            new KeyValuePair<string, string>("ReturnPolicy", "MoneyBack")
        });

        await EnsureAuthenticatedAsync();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        var response = await _client.PostAsync("/api/items", content);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var json = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        json.Should().ContainKey("id");
        json["type"].ToString().Should().Be("1"); // 1 = FixedPrice
    }

    [Fact]
    public async Task CreateItemWithReservePrice_Returns201AndCorrectReserve()
    {
        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("Title", "Rare Coin With Reserve"),
            new KeyValuePair<string, string>("Description", "Has hidden reserve price"),
            new KeyValuePair<string, string>("CategoryId", "1"),
            new KeyValuePair<string, string>("Type", "Auction"),
            new KeyValuePair<string, string>("Condition", "Refurbished"),
            new KeyValuePair<string, string>("StartPrice", "10.00"),
            new KeyValuePair<string, string>("ReservePrice", "50.00"),
            new KeyValuePair<string, string>("BestOfferEnabled", "true")
        });

        await EnsureAuthenticatedAsync();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        var response = await _client.PostAsync("/api/items", content);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var json = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        float reserve = float.Parse(json!["reservePrice"]!.ToString());
        reserve.Should().Be(50.0f);
    }

    [Fact]
    public async Task CreateWithoutTitle_Returns400()
    {
        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("CategoryId", "1"),
            new KeyValuePair<string, string>("Type", "FixedPrice"),
            new KeyValuePair<string, string>("Condition", "New"),
            new KeyValuePair<string, string>("StartPrice", "1.00")
        });

        await EnsureAuthenticatedAsync();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        var response = await _client.PostAsync("/api/items", content);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateWithNegativePrice_Returns400()
    {
        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("Title", "Bad Price"),
            new KeyValuePair<string, string>("CategoryId", "1"),
            new KeyValuePair<string, string>("Type", "FixedPrice"),
            new KeyValuePair<string, string>("Condition", "New"),
            new KeyValuePair<string, string>("StartPrice", "-5.00")
        });

        await EnsureAuthenticatedAsync();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        var response = await _client.PostAsync("/api/items", content);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateBuyItNowLessThanStartPrice_Returns400()
    {
        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("Title", "Bad BuyItNow"),
            new KeyValuePair<string, string>("CategoryId", "1"),
            new KeyValuePair<string, string>("Type", "Auction"),
            new KeyValuePair<string, string>("Condition", "New"),
            new KeyValuePair<string, string>("StartPrice", "100.00"),
            new KeyValuePair<string, string>("BuyItNowPrice", "50.00")
        });

        await EnsureAuthenticatedAsync();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        var response = await _client.PostAsync("/api/items", content);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    #endregion

    #region Item Read Tests

    [Fact]
    public async Task GetItemById_Returns200()
    {
        var response = await _client.GetAsync("/api/items/1");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        json.Should().ContainKey("title");
    }

    [Fact]
    public async Task GetNonExistentItem_Returns404()
    {
        var response = await _client.GetAsync("/api/items/99999");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetItemsList_Returns200AndPagedResult()
    {
        var response = await _client.GetAsync("/api/items?page=1&pageSize=10");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        json.Should().ContainKey("items");
    }

    #endregion

    #region Item Update Tests

    [Fact]
    public async Task UpdateItemTitle_Returns200AndUpdatedTitle()
    {
        // Create an item first
        var createContent = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("Title", "Original Title"),
            new KeyValuePair<string, string>("Description", "Test item"),
            new KeyValuePair<string, string>("CategoryId", "1"),
            new KeyValuePair<string, string>("Type", "Auction"),
            new KeyValuePair<string, string>("Condition", "New"),
            new KeyValuePair<string, string>("StartPrice", "5.00")
        });
        await EnsureAuthenticatedAsync();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        var createResponse = await _client.PostAsync("/api/items", createContent);
        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var createJson = await createResponse.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        int itemId = int.Parse(createJson!["id"]!.ToString());

        // Update it
        var updateContent = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("Title", "Updated Title")
        });
        var updateResponse = await _client.PutAsync($"/api/items/{itemId}", updateContent);

        updateResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var updateJson = await updateResponse.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        updateJson!["title"]!.ToString().Should().Be("Updated Title");
    }

    [Fact]
    public async Task UpdateItemUnauthorized_Returns401Or403()
    {
        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("Title", "Hacked")
        });
        var freshClient = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        freshClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "fake_token");
        var response = await freshClient.PutAsync("/api/items/1", content);

        response.StatusCode.Should().BeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);
    }

    #endregion

    #region Item Delete Tests

    [Fact]
    public async Task DeleteItem_Returns200()
    {
        // Create an item first
        var createContent = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("Title", "Delete Me"),
            new KeyValuePair<string, string>("Description", "Will be deleted"),
            new KeyValuePair<string, string>("CategoryId", "1"),
            new KeyValuePair<string, string>("Type", "Auction"),
            new KeyValuePair<string, string>("Condition", "New"),
            new KeyValuePair<string, string>("StartPrice", "5.00")
        });
        await EnsureAuthenticatedAsync();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        var createResponse = await _client.PostAsync("/api/items", createContent);
        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var createJson = await createResponse.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        int itemId = int.Parse(createJson!["id"]!.ToString());

        // Delete it
        var response = await _client.DeleteAsync($"/api/items/{itemId}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task DeleteNonExistentItem_Returns404()
    {
        await EnsureAuthenticatedAsync();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        var response = await _client.DeleteAsync("/api/items/99999");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    #endregion

    #region Search & Browse Tests

    [Fact]
    public async Task SearchByKeyword_Returns200AndItems()
    {
        var response = await _client.GetAsync("/api/items?q=vintage&page=1&pageSize=5");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        json.Should().ContainKey("items");
    }

    [Fact]
    public async Task FilterByTypeAuction_Returns200()
    {
        var response = await _client.GetAsync("/api/items?type=Auction&sortBy=newest");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task SortByPriceAscending_Returns200()
    {
        var response = await _client.GetAsync("/api/items?sortBy=price_asc&page=1&pageSize=5");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task FilterBestOffer_Returns200()
    {
        var response = await _client.GetAsync("/api/items?bestOffer=true");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task DropdownWidgets_Render_CustomWrappersAroundNativeControls()
    {
        // Browse page: the four filter selects keep their native <select>
        // (the form-binding contract) inside the custom <bbb-select> widgets,
        // plus the header and drawer search bars each carry a category tree
        // picker (data-bbb-tree-select) — 6 selects in total.
        var browse = await _client.GetAsync("/Items/Browse");
        browse.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = await browse.Content.ReadAsStringAsync();
        (html.Split("data-bbb-select").Length - 1).Should().Be(6);
        (html.Split("<select ").Length - 1).Should().Be(6);
        (html.Split("data-bbb-tree-select").Length - 1).Should().Be(3);

        // Authenticated header: log in through the MVC form (the session — not
        // the API JWT — is what _Layout reads) and verify the user menu is the
        // custom <bbb-dropdown> widget, not the old data-auto-close one.
        await EnsureAuthenticatedAsync();
        var loginPage = await _client.GetAsync("/Auth/Login");
        var loginHtml = await loginPage.Content.ReadAsStringAsync();
        var tokenMatch = Regex.Match(loginHtml, "__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        tokenMatch.Success.Should().BeTrue("the login page must carry an antiforgery token");
        var loginResult = await _client.PostAsync("/Auth/Login", new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("Email", _testEmail),
            new KeyValuePair<string, string>("Password", "TestPass1234"),
            new KeyValuePair<string, string>("__RequestVerificationToken", tokenMatch.Groups[1].Value),
        }));
        loginResult.StatusCode.Should().Be(HttpStatusCode.Redirect, "a successful form login redirects");

        var home = await _client.GetAsync("/");
        home.StatusCode.Should().Be(HttpStatusCode.OK);
        var homeHtml = await home.Content.ReadAsStringAsync();
        homeHtml.Should().Contain("data-bbb-dropdown");
        homeHtml.Should().Contain("bbb-dropdown-menu");
        homeHtml.Should().NotContain("data-auto-close");
    }

    [Fact]
    public async Task CategoryFilter_IncludesSubCategoryItems_AndTreeCountsAggregate()
    {
        await EnsureAuthenticatedAsync();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _token);

        using var scope = _factory.Services.CreateScope();
        var itemService = scope.ServiceProvider.GetRequiredService<IItemService>();

        // Resolve category ids by name — seed order must not leak into assertions.
        var flatCats = await itemService.GetAllCategoriesFlatAsync();
        var electronicsId = flatCats.Single(c => c.Name == "Electronics").Id;
        var camerasId = flatCats.Single(c => c.Name == "Cameras & Photo").Id;
        var unrelatedRootId = flatCats.Single(c => c.Name == "Fashion").Id;

        // "Cameras & Photo" is a subcategory of "Electronics".
        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("Title", "Branch Filter Test Camera"),
            new KeyValuePair<string, string>("Description", "Verifies category branch filtering"),
            new KeyValuePair<string, string>("CategoryId", camerasId.ToString()),
            new KeyValuePair<string, string>("Type", "FixedPrice"),
            new KeyValuePair<string, string>("Condition", "Used"),
            new KeyValuePair<string, string>("StartPrice", "10.00"),
            new KeyValuePair<string, string>("ShippingType", "Free"),
            new KeyValuePair<string, string>("ReturnPolicy", "MoneyBack")
        });
        var created = await _client.PostAsync("/api/items", content);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var createdJson = await created.Content.ReadFromJsonAsync<JsonElement>();
        var itemId = createdJson.GetProperty("id").GetInt32();

        // The root-category filter must include items from its subcategories…
        var rootResponse = await _client.GetAsync($"/api/items?categoryId={electronicsId}&page=1&pageSize=100");
        rootResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var rootJson = await rootResponse.Content.ReadFromJsonAsync<JsonElement>();
        var rootIds = rootJson.GetProperty("items").EnumerateArray()
            .Select(i => i.GetProperty("id").GetInt32()).ToList();
        rootIds.Should().Contain(itemId);

        // …and an unrelated root must not.
        var otherResponse = await _client.GetAsync($"/api/items?categoryId={unrelatedRootId}&page=1&pageSize=100");
        otherResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var otherJson = await otherResponse.Content.ReadFromJsonAsync<JsonElement>();
        var otherIds = otherJson.GetProperty("items").EnumerateArray()
            .Select(i => i.GetProperty("id").GetInt32()).ToList();
        otherIds.Should().NotContain(itemId);

        // The category tree aggregates active listing counts up to the roots.
        var tree = await itemService.GetCategoryTreeAsync();
        var electronics = tree.Single(c => c.Name == "Electronics");
        var cameras = electronics.Children.Single(c => c.Name == "Cameras & Photo");
        cameras.ItemCount.Should().BeGreaterThanOrEqualTo(1);
        electronics.ItemCount.Should().BeGreaterThanOrEqualTo(cameras.ItemCount);
    }

    [Fact]
    public async Task CategoryTaxonomy_IsThreeTiersDeep_WithTreeOrderedFlatPaths()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var itemService = scope.ServiceProvider.GetRequiredService<IItemService>();

        // Three tiers: 8 roots → subcategories → sub-subcategories.
        var tree = await itemService.GetCategoryTreeAsync();
        tree.Should().HaveCount(8);
        tree.Should().OnlyContain(root => root.Children.Count > 0);
        tree.SelectMany(r => r.Children).Should().OnlyContain(sub => sub.Children.Count > 0);
        tree.SelectMany(r => r.Children).SelectMany(s => s.Children).Should().NotBeEmpty();

        // The flat list is in tree order (parent before child) and carries the
        // full display path for dropdowns.
        var flat = await itemService.GetAllCategoriesFlatAsync();
        flat.Should().HaveCount(await db.Categories.CountAsync());

        var electronicsIdx = flat.FindIndex(c => c.Name == "Electronics");
        var camerasIdx = flat.FindIndex(c => c.Name == "Cameras & Photo");
        var lensesIdx = flat.FindIndex(c => c.Name == "Lenses & Filters");
        electronicsIdx.Should().BeGreaterThanOrEqualTo(0).And.BeLessThan(camerasIdx);
        camerasIdx.Should().BeGreaterThan(electronicsIdx).And.BeLessThan(lensesIdx);
        flat[camerasIdx].Path.Should().Be("Electronics > Cameras & Photo");
        flat[lensesIdx].Path.Should().Be("Electronics > Cameras & Photo > Lenses & Filters");
        flat[camerasIdx].ParentName.Should().Be("Electronics");
        flat[electronicsIdx].ParentName.Should().BeNull();
    }

    [Fact]
    public async Task CategorySeeder_Rerun_IsIdempotent()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var itemService = scope.ServiceProvider.GetRequiredService<IItemService>();

        var before = await itemService.GetAllCategoriesFlatAsync();
        await CategorySeeder.SeedCategoriesAsync(db);
        var after = await itemService.GetAllCategoriesFlatAsync();

        after.Should().HaveCount(before.Count);
        after.Select(c => c.Id).Should().BeEquivalentTo(before.Select(c => c.Id));
        // Names stay globally unique (the spec's contract for path display).
        after.Select(c => c.Name).Distinct().Should().HaveCount(after.Count);
    }

    [Fact]
    public async Task CategoryTree_HandCraftedParentCycle_StillSurfacedByTreeAndFlat()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var itemService = scope.ServiceProvider.GetRequiredService<IItemService>();

        // A parent cycle can only arise from hand-crafted rows (seeder/API
        // cannot produce one). Both tree and flat listings must surface the
        // trapped nodes instead of silently dropping them.
        var a = new Category { Name = "ZZ Cycle A" };
        var b = new Category { Name = "ZZ Cycle B" };
        db.Categories.AddRange(a, b);
        await db.SaveChangesAsync();
        a.ParentId = b.Id;
        b.ParentId = a.Id;
        await db.SaveChangesAsync();

        try
        {
            var tree = await itemService.GetCategoryTreeAsync();
            tree.Should().Contain(c => c.Name == "ZZ Cycle A");
            tree.Should().Contain(c => c.Name == "ZZ Cycle B");

            var flat = await itemService.GetAllCategoriesFlatAsync();
            flat.Should().Contain(c => c.Name == "ZZ Cycle A");
            flat.Should().Contain(c => c.Name == "ZZ Cycle B");
        }
        finally
        {
            // Restore the pristine taxonomy for the other tests.
            a.ParentId = null;
            b.ParentId = null;
            await db.SaveChangesAsync();
            db.Categories.RemoveRange(a, b);
            await db.SaveChangesAsync();
        }
    }

    [Theory]
    [InlineData("iPhone 13 Pro 128GB Unlocked", "Smartphones")]
    [InlineData("Canon EOS Mirrorless Camera with Lens", "DSLR & Mirrorless Cameras")]
    [InlineData("Nike Air Max Running Sneakers Size 42", "Sneakers")]
    [InlineData("Vintage Leather Sofa Mid Century", "Sofas & Sectionals")]
    [InlineData("Harry Potter Novel Hardback", "Fiction & Literature")]
    public async Task SuggestCategory_ReturnsBestMatch_ForTypicalTitles(string title, string expectedName)
    {
        var response = await _client.GetAsync("/api/items/suggest-category?q=" + Uri.EscapeDataString(title));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        json.GetProperty("name").GetString().Should().Be(expectedName);
        json.GetProperty("path").GetString().Should().Contain(" > ");
    }

    [Fact]
    public async Task SuggestCategory_NoMatch_ReturnsNoContent()
    {
        var response = await _client.GetAsync("/api/items/suggest-category?q=" + Uri.EscapeDataString("zzz qqq xxx"));
        // No suggestion → 204 (Ok(null) collapses to No Content).
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task SearchPlacement_HeroOnlyOnHome_HeaderSuppressedThere()
    {
        var home = await _client.GetAsync("/");
        home.StatusCode.Should().Be(HttpStatusCode.OK);
        var homeHtml = await home.Content.ReadAsStringAsync();
        // The home page carries exactly one search form — the hero one.
        (homeHtml.Split("role=\"search\"").Length - 1).Should().Be(1);
        homeHtml.Should().Contain("name=\"q\"");
        homeHtml.Should().Contain("/Items/Browse");
        // The hero search bar carries a hierarchical category picker (tree
        // select over the flat full-path options) next to the keyword input,
        // binding to Browse's categoryId.
        homeHtml.Should().Contain("name=\"categoryId\"");
        (homeHtml.Split("data-bbb-tree-select").Length - 1).Should().Be(1);

        var browse = await _client.GetAsync("/Items/Browse");
        browse.StatusCode.Should().Be(HttpStatusCode.OK);
        var browseHtml = await browse.Content.ReadAsStringAsync();
        // Every other page keeps the header + drawer search bars.
        (browseHtml.Split("role=\"search\"").Length - 1).Should().Be(2);
    }

    [Fact]
    public async Task Create_Page_CategoryIsARequiredSelect_WithThreeTierPaths()
    {
        var create = await _client.GetAsync("/Items/Create");
        create.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = await create.Content.ReadAsStringAsync();

        // The datalist + hidden-input combo is gone…
        html.Should().NotContain("CategoryIdInput");
        html.Should().NotContain("CategoryIdSearch");
        html.Should().NotContain("<datalist");
        // …replaced by a real, browser-validated select carrying full paths.
        var categorySelect = Regex.Match(html, "<select[^>]*id=\"CategoryId\"[^>]*>");
        categorySelect.Success.Should().BeTrue("the category must be a real <select>");
        categorySelect.Value.Should().Contain("required");
        html.Should().Contain("Electronics &gt; Cameras &amp; Photo");
        // The auto-categorization wiring is present.
        html.Should().Contain("suggest-category");
    }

    #endregion

    #region User Items Tests

    [Fact]
    public async Task GetUserItems_Returns200AndPagedResult()
    {
        await EnsureAuthenticatedAsync();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        int userId = _userId;

        var response = await _client.GetAsync($"/api/items/user/{userId}?page=1&pageSize=10");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        json.TryGetProperty("items", out _).Should().BeTrue();
        json.TryGetProperty("totalCount", out _).Should().BeTrue();
    }

    [Fact]
    public async Task GetUserItems_OtherUsersId_Returns403()
    {
        await EnsureAuthenticatedAsync();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _token);

        // Request another user's items — must be forbidden, not 200
        var response = await _client.GetAsync("/api/items/user/999999?page=1&pageSize=10");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    #endregion

    #region Security Tests

    [Fact]
    public async Task CreateItem_ForgedUserIdHeader_IsRejected()
    {
        // The legacy X-User-Id fallback was an authentication bypass:
        // a forged header must NOT create an authenticated principal.
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-User-Id", "1");

        var content = new MultipartFormDataContent();
        content.Add(new StringContent("Forged Header Item"), "Title");
        content.Add(new StringContent("Should not be created"), "Description");
        content.Add(new StringContent("1"), "CategoryId");
        content.Add(new StringContent("FixedPrice"), "Type");
        content.Add(new StringContent("New"), "Condition");
        content.Add(new StringContent("10.00"), "StartPrice");

        var response = await client.PostAsync("/api/items", content);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CreateItem_ForgedUserIdCookie_IsRejected()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("Cookie", "bidbybits_userid=1");

        var content = new MultipartFormDataContent();
        content.Add(new StringContent("Forged Cookie Item"), "Title");
        content.Add(new StringContent("Should not be created"), "Description");
        content.Add(new StringContent("1"), "CategoryId");
        content.Add(new StringContent("FixedPrice"), "Type");
        content.Add(new StringContent("New"), "Condition");
        content.Add(new StringContent("10.00"), "StartPrice");

        var response = await client.PostAsync("/api/items", content);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CreateItem_ForgedJwtToken_IsRejected()
    {
        // Unsigned/forged JWT must not pass [Authorize]
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "eyJhbGciOiJub25lIn0.eyJzdWIiOiIxIn0.");

        var content = new MultipartFormDataContent();
        content.Add(new StringContent("Forged Token Item"), "Title");
        content.Add(new StringContent("Should not be created"), "Description");
        content.Add(new StringContent("1"), "CategoryId");
        content.Add(new StringContent("FixedPrice"), "Type");
        content.Add(new StringContent("New"), "Condition");
        content.Add(new StringContent("10.00"), "StartPrice");

        var response = await client.PostAsync("/api/items", content);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    #endregion

    #region Sweep Tests — Order Lifecycle, Cancel Rules, Pagination, Delete Guard, Bid Re-entry

    private async Task<List<int>> SeedUsersAsync(ApplicationDbContext db, string tag, int count)
    {
        var users = Enumerable.Range(0, count).Select(i => new User
        {
            Email = $"{tag}_u{i}_{Guid.NewGuid():N}@example.com",
            PasswordHash = "not-a-real-hash",
            DisplayName = $"{tag} user {i}",
            Role = UserRole.Buyer
        }).ToList();
        db.Users.AddRange(users);
        await db.SaveChangesAsync();
        return users.Select(u => u.Id).ToList();
    }

    private async Task<int> SeedItemAsync(ApplicationDbContext db, int ownerId, ItemStatus status, ItemType type = ItemType.Auction)
    {
        var item = new Item
        {
            Title = $"Sweep item {Guid.NewGuid():N}"[..40],
            Description = "Sweep test item.",
            StartPrice = 10m,
            Type = type,
            Condition = ItemCondition.New,
            OwnerId = ownerId,
            CategoryId = 1,
            Status = status,
            AuctionEnd = type == ItemType.Auction ? DateTime.UtcNow.AddHours(1) : null
        };
        db.Items.Add(item);
        await db.SaveChangesAsync();
        return item.Id;
    }

    private async Task<int> SeedOrderAsync(ApplicationDbContext db, int itemId, int buyerId, int sellerId, OrderStatus status)
    {
        var order = new Order
        {
            ItemId = itemId,
            BuyerId = buyerId,
            SellerId = sellerId,
            FinalPrice = 10m,
            Status = status
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync();
        return order.Id;
    }

    [Fact]
    public async Task ConfirmReceipt_DeliveredOrder_BecomesCompleted()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var orderService = scope.ServiceProvider.GetRequiredService<IOrderService>();
        var ids = await SeedUsersAsync(db, "confirm", 2);
        var itemId = await SeedItemAsync(db, ids[0], ItemStatus.Sold);
        var orderId = await SeedOrderAsync(db, itemId, ids[1], ids[0], OrderStatus.Delivered);

        var (success, error) = await orderService.ConfirmReceiptAsync(orderId, ids[1]);

        success.Should().BeTrue(error);
        (await db.Orders.AsNoTracking().SingleAsync(o => o.Id == orderId))
            .Status.Should().Be(OrderStatus.Completed);
    }

    [Fact]
    public async Task ConfirmReceipt_NonDeliveredOrder_IsRejected()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var orderService = scope.ServiceProvider.GetRequiredService<IOrderService>();
        var ids = await SeedUsersAsync(db, "confirmneg", 2);
        var itemId = await SeedItemAsync(db, ids[0], ItemStatus.Sold);
        var orderId = await SeedOrderAsync(db, itemId, ids[1], ids[0], OrderStatus.Pending);

        var (success, error) = await orderService.ConfirmReceiptAsync(orderId, ids[1]);

        success.Should().BeFalse();
        error.Should().NotBeNullOrEmpty();
        (await db.Orders.AsNoTracking().SingleAsync(o => o.Id == orderId))
            .Status.Should().Be(OrderStatus.Pending);
    }

    [Fact]
    public async Task CancelOrder_SellerOnExpiredAuctionItem_IsRejected()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var orderService = scope.ServiceProvider.GetRequiredService<IOrderService>();
        var ids = await SeedUsersAsync(db, "cancelax", 2);
        var itemId = await SeedItemAsync(db, ids[0], ItemStatus.Expired);
        var orderId = await SeedOrderAsync(db, itemId, ids[1], ids[0], OrderStatus.Pending);

        var (success, error, actorIsSeller) = await orderService.CancelOrderAsync(orderId, ids[0]);

        success.Should().BeFalse();
        error.Should().NotBeNullOrEmpty();
        actorIsSeller.Should().BeFalse();
        (await db.Orders.AsNoTracking().SingleAsync(o => o.Id == orderId))
            .Status.Should().Be(OrderStatus.Pending);
    }

    [Fact]
    public async Task CancelOrder_SellerOnBinPurchaseOfAuctionItem_IsAllowed()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var orderService = scope.ServiceProvider.GetRequiredService<IOrderService>();
        var ids = await SeedUsersAsync(db, "cancelbin", 3);
        // Auction item that drew bids but was bought via Buy-It-Now:
        // the item is Sold (not Expired), so the seller keeps cancel rights.
        var itemId = await SeedItemAsync(db, ids[0], ItemStatus.Sold);
        db.Bids.Add(new Bid { ItemId = itemId, UserId = ids[2], Amount = 15m });
        var item = await db.Items.SingleAsync(i => i.Id == itemId);
        item.CurrentHighestBid = 15m;
        await db.SaveChangesAsync();
        var orderId = await SeedOrderAsync(db, itemId, ids[1], ids[0], OrderStatus.Pending);

        var (success, error, actorIsSeller) = await orderService.CancelOrderAsync(orderId, ids[0]);

        success.Should().BeTrue(error);
        actorIsSeller.Should().BeTrue();
        (await db.Orders.AsNoTracking().SingleAsync(o => o.Id == orderId))
            .Status.Should().Be(OrderStatus.Cancelled);
        // Sold item is restored to Active on cancel (existing semantics).
        (await db.Items.AsNoTracking().SingleAsync(i => i.Id == itemId))
            .Status.Should().Be(ItemStatus.Active);
    }

    [Fact]
    public async Task OrderLists_Pagination_ReturnsTotalCountAndPageSlices()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var orderService = scope.ServiceProvider.GetRequiredService<IOrderService>();
        var ids = await SeedUsersAsync(db, "paging", 2);
        var itemId = await SeedItemAsync(db, ids[0], ItemStatus.Sold);
        for (int i = 0; i < 25; i++)
            await SeedOrderAsync(db, itemId, ids[1], ids[0], OrderStatus.Pending);

        var (success, _, page1, total) = await orderService.GetBuyerOrdersAsync(ids[1], 1, 20);
        success.Should().BeTrue();
        total.Should().Be(25);
        page1.Should().HaveCount(20);

        var (_, _, page2, total2) = await orderService.GetBuyerOrdersAsync(ids[1], 2, 20);
        total2.Should().Be(25);
        page2.Should().HaveCount(5);

        var (_, _, sellerPage, sellerTotal) = await orderService.GetSellerOrdersAsync(ids[0], 1, 20);
        sellerTotal.Should().Be(25);
        sellerPage.Should().HaveCount(20);
    }

    [Fact]
    public async Task DeleteItem_ItemWithAnyOrder_IsRejectedAndItemKept()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var itemService = scope.ServiceProvider.GetRequiredService<IItemService>();
        var ids = await SeedUsersAsync(db, "delguard", 2);
        var itemId = await SeedItemAsync(db, ids[0], ItemStatus.Cancelled, ItemType.FixedPrice);
        // Even a Cancelled order carries the Restrict FK — the guard must
        // fire before any image/file side effects.
        await SeedOrderAsync(db, itemId, ids[1], ids[0], OrderStatus.Cancelled);

        var (success, error) = await itemService.DeleteItemAsync(itemId, ids[0]);

        success.Should().BeFalse();
        error.Should().NotBeNullOrEmpty();
        (await db.Items.AsNoTracking().AnyAsync(i => i.Id == itemId)).Should().BeTrue();
    }

    [Fact]
    public async Task PlaceBid_OutbidBidderMayRebid_WhileTopBidderIsBlocked()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var ids = await SeedUsersAsync(db, "bidre", 3); // [0] seller, [1] alice, [2] bob
        var itemId = await SeedItemAsync(db, ids[0], ItemStatus.Active);

        // Each bid runs in its own DI scope: PlaceBidAsync validates against
        // a freshly tracked item and gates the write with ExecuteUpdate on
        // CurrentHighestBid. Reusing one scope would keep a stale tracked
        // item (raw SQL updates do not refresh the change tracker), unlike
        // production where every request gets a fresh scope.
        async Task<(bool success, string? error)> Bid(int bidderId, decimal amount)
        {
            using var s = _factory.Services.CreateScope();
            var bidService = s.ServiceProvider.GetRequiredService<IBidService>();
            var (ok, err, _) = await bidService.PlaceBidAsync(itemId, bidderId, amount);
            return (ok, err);
        }

        (await Bid(ids[1], 10m)).success.Should().BeTrue();
        (await Bid(ids[2], 15m)).success.Should().BeTrue();
        // Regression: Alice was outbid, so she may bid again (previously
        // every past bidder was locked out with a misleading message).
        (await Bid(ids[1], 20m)).success.Should().BeTrue();
        // Alice is now the top bidder — bidding against herself is refused.
        var (blocked, blockedError) = await Bid(ids[1], 25m);
        blocked.Should().BeFalse();
        blockedError.Should().NotBeNullOrEmpty();

        (await db.Items.AsNoTracking().SingleAsync(i => i.Id == itemId))
            .CurrentHighestBid.Should().Be(20m);
    }

    #endregion
}
