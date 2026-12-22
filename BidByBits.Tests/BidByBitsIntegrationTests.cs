using BidByBits.Data;
using BidByBits.Services.Items;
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
        // (the form-binding contract) inside the custom <bbb-select> widgets.
        var browse = await _client.GetAsync("/Items/Browse");
        browse.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = await browse.Content.ReadAsStringAsync();
        (html.Split("data-bbb-select").Length - 1).Should().Be(4);
        (html.Split("<select ").Length - 1).Should().Be(4);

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

        // "Cameras & Photo" (2) is a subcategory of "Electronics" (1).
        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("Title", "Branch Filter Test Camera"),
            new KeyValuePair<string, string>("Description", "Verifies category branch filtering"),
            new KeyValuePair<string, string>("CategoryId", "2"),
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
        var rootResponse = await _client.GetAsync("/api/items?categoryId=1&page=1&pageSize=100");
        rootResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var rootJson = await rootResponse.Content.ReadFromJsonAsync<JsonElement>();
        var rootIds = rootJson.GetProperty("items").EnumerateArray()
            .Select(i => i.GetProperty("id").GetInt32()).ToList();
        rootIds.Should().Contain(itemId);

        // …and an unrelated root must not.
        var otherResponse = await _client.GetAsync("/api/items?categoryId=14&page=1&pageSize=100");
        otherResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var otherJson = await otherResponse.Content.ReadFromJsonAsync<JsonElement>();
        var otherIds = otherJson.GetProperty("items").EnumerateArray()
            .Select(i => i.GetProperty("id").GetInt32()).ToList();
        otherIds.Should().NotContain(itemId);

        // The category tree aggregates active listing counts up to the roots.
        using var scope = _factory.Services.CreateScope();
        var itemService = scope.ServiceProvider.GetRequiredService<IItemService>();
        var tree = await itemService.GetCategoryTreeAsync();
        var electronics = tree.Single(c => c.Name == "Electronics");
        var cameras = electronics.Children.Single(c => c.Name == "Cameras & Photo");
        cameras.ItemCount.Should().BeGreaterThanOrEqualTo(1);
        electronics.ItemCount.Should().BeGreaterThanOrEqualTo(cameras.ItemCount);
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
}
