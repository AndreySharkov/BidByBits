using BidByBits.Data;
using BidByBits.Services.Seeding;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Net;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace BidByBits.Tests;

/// <summary>
/// WebApplicationFactory that uses a temp-file SQLite database, applies EF migrations on startup,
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
        builder.ConfigureServices(services =>
        {
            var descriptor = services.SingleOrDefault(d =>
                d.ServiceType == typeof(DbContextOptions<ApplicationDbContext>));
            if (descriptor != null)
                services.Remove(descriptor);

            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlite($"Data Source={_dbPath}"));
        });
    }

    public async Task InitializeAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        // Apply migrations to create all tables
        await db.Database.MigrateAsync();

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
    private static string _testEmail = $"test_{Guid.NewGuid():N}@example.com";
    private static string _token = string.Empty;

    public BidByBitsIntegrationTests(BidByBitsWebApplicationFactory factory)
    {
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    public Task InitializeAsync() => Task.CompletedTask;
    public Task DisposeAsync() => Task.CompletedTask;

    #region Auth Tests

    [Fact]
    public async Task RegisterSeller_Returns200AndToken()
    {
        var payload = new { displayName = "Test Seller", email = _testEmail, password = "TestPass1234", role = "Seller" };
        var response = await _client.PostAsync("/api/auth/register", new StringContent(
            JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        json.Should().ContainKey("token");
        _token = json!["token"]!.ToString();
    }

    [Fact]
    public async Task LoginSeller_Returns200AndToken()
    {
        var payload = new { email = _testEmail, password = "TestPass1234" };
        var response = await _client.PostAsync("/api/auth/login", new StringContent(
            JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        json.Should().ContainKey("token");
        _token = json!["token"]!.ToString();
    }

    [Fact]
    public async Task RegisterDuplicateEmail_Returns400()
    {
        var payload = new { displayName = "Dup", email = _testEmail, password = "TestPass1234", role = "Buyer" };
        var response = await _client.PostAsync("/api/auth/register", new StringContent(
            JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task LoginWrongPassword_Returns401()
    {
        var payload = new { email = _testEmail, password = "WrongPass123" };
        var response = await _client.PostAsync("/api/auth/login", new StringContent(
            JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task LoginNonexistentUser_Returns401()
    {
        var payload = new { email = "nonexistent@example.com", password = "TestPass1234" };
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
        var factory = (BidByBitsWebApplicationFactory)_client.GetContext();
        var freshClient = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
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

    #endregion

    #region User Items Tests

    [Fact]
    public async Task GetUserItems_Returns200AndList()
    {
        // Get user ID from login
        var payload = new { email = _testEmail, password = "TestPass1234" };
        var loginResponse = await _client.PostAsync("/api/auth/login", new StringContent(
            JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"));
        var loginJson = await loginResponse.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        int userId = int.Parse(loginJson!["userId"]!.ToString());

        var response = await _client.GetAsync($"/api/items/user/{userId}?page=1&pageSize=10");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var items = await response.Content.ReadFromJsonAsync<List<object>>();
        items.Should().NotBeNull();
    }

    #endregion
}
