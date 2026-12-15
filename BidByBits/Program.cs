using BidByBits.Data;
using BidByBits.Data.Models;
using BidByBits.Localization;
using BidByBits.Middleware;
using BidByBits.Models;
using BidByBits.Services.Auth;
using BidByBits.Services.Bids;
using BidByBits.Services.Items;
using BidByBits.Services.Orders;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.Globalization;

var options = new WebApplicationOptions { WebRootPath = "wwwroot" };
var builder = WebApplication.CreateBuilder(options);

// Add services to the container.
builder.Services.AddControllersWithViews()
    .AddViewLocalization()
    // Localize DataAnnotation validation messages (Required/MinLength/Range/...):
    // each attribute carries an explicit ErrorMessage that acts as the resx lookup
    // key (the default message template, e.g. "The {0} field is required."); {0} is
    // replaced with the member display name set via [Display(Name=...)], which is
    // itself looked up in the same resx (e.g. "Email" -> "Имейл"), so form
    // validation feedback matches the UI language. See SharedResource.resx for keys.
    .AddDataAnnotationsLocalization(options =>
        options.DataAnnotationLocalizerProvider = (type, factory) =>
            factory.Create(typeof(BidByBits.Data.Resources.SharedResource)));

// Localization: Bulgarian is the default UI language, English is the alternative.
// Only the UI culture (display language) is localized. The data/working culture
// is kept invariant so decimal parsing, model binding and JSON stay culture-safe
// (bg-BG uses "," as the decimal separator, which would otherwise break numeric
// form inputs like "49.99").
builder.Services.AddLocalization();
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    var uiCultures = new[] { "bg-BG", "en-US" };
    // Default: Bulgarian UI, invariant data culture.
    options.DefaultRequestCulture = new RequestCulture(
        culture: CultureInfo.InvariantCulture.Name,
        uiCulture: "bg-BG");
    // Data cultures: invariant only, so number/date parsing never depends on UI language.
    options.SupportedCultures = new List<CultureInfo> { CultureInfo.InvariantCulture };
    // UI cultures: the languages the user can switch between.
    options.SupportedUICultures = uiCultures.Select(c => new CultureInfo(c)).ToList();
    // Only the user's explicit cookie choice overrides the Bulgarian default.
    // (No Accept-Language fallback: a Bulgarian marketplace should not flip to
    // English just because the visitor's device happens to be in English.)
    options.RequestCultureProviders = new IRequestCultureProvider[]
    {
        new CultureCookieProvider()
    };
});

// Enable session for MVC auth
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(8);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// Register DbContext with SQLite (dev) — swap to SQL Server for production
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Data Source=bidbybits.db";
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite(connectionString));

// JWT Authentication for API endpoints
builder.Services.Configure<JwtAuthOptions>(builder.Configuration.GetSection("JwtAuth"));

var jwtOptions = builder.Configuration.GetSection("JwtAuth").Get<JwtAuthOptions>() ?? new JwtAuthOptions();
if (string.IsNullOrEmpty(jwtOptions.SecretKey))
    jwtOptions.SecretKey = "BidByBits-Dev-Secret-Key-2026-MustBeAtLeast32CharsLong!";

var key = System.Text.Encoding.UTF8.GetBytes(jwtOptions.SecretKey);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidAudience = jwtOptions.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(key)
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader();
    });
});

// Register AuthService
builder.Services.AddScoped<IAuthService, AuthService>();

// Register ItemService
builder.Services.AddScoped<IItemService, ItemService>();

// Register BidService
builder.Services.AddScoped<IBidService, BidService>();

// Register OrderService
builder.Services.AddScoped<IOrderService, OrderService>();

var app = builder.Build();

// Ensure uploads directory exists
var uploadsDir = Path.Combine(app.Environment.WebRootPath, "uploads", "items");
Directory.CreateDirectory(uploadsDir);

// Database migrations already applied via `dotnet ef database update` — skip here to avoid SQLite lock issues
// Categories are seeded in test factory InitializeAsync

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseRequestLocalization();
app.UseHttpsRedirection();
app.UseCors("AllowAll");
app.UseSession();
app.UseJwtAuth();
app.UseAuthentication();
app.UseAuthorization();

// Map API controller routes (for [ApiController] controllers)
app.MapControllers();

// Static assets may not be available in test environments
try
{
    app.MapStaticAssets();
    app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}")
        .WithStaticAssets();
}
catch (Exception)
{
    // Static assets not available (e.g. test environment), fall back to controller routing only
    app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}");
}

app.Run();
