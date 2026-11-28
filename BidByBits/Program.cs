using BidByBits.Data;
using BidByBits.Models;
using BidByBits.Services.Auth;
using BidByBits.Middleware;
using BidByBits.Services.Bids;
using BidByBits.Services.Items;
using BidByBits.Services.Seeding;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var options = new WebApplicationOptions { WebRootPath = "wwwroot" };
var builder = WebApplication.CreateBuilder(options);

// Add services to the container.
builder.Services.AddControllersWithViews();

// Register DbContext with SQLite (dev) — swap to SQL Server for production
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Data Source=bidbybits.db";
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite(connectionString));

// JWT Authentication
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

// Database already exists with schema — skip EnsureCreated (type mismatches in legacy DB)
// using (var scope = builder.Services.BuildServiceProvider().CreateScope())
// {
//     var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
//     db.Database.EnsureCreated();
// }

var app = builder.Build();

// Ensure uploads directory exists
var uploadsDir = Path.Combine(app.Environment.WebRootPath, "uploads", "items");
Directory.CreateDirectory(uploadsDir);

// Database migrations already applied via `dotnet ef database update` — skip here to avoid SQLite lock issues

// Seed default categories if none exist
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await CategorySeeder.SeedCategoriesAsync(db);
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseCors("AllowAll");
app.UseJwtAuth();  // Bridge localStorage JWT to MVC User principal
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
