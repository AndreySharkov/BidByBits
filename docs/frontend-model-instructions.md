# Frontend Model Instructions — BidByBits ASP.NET Core MVC

## Project Overview

BidByBits is a bid-and-buy marketplace platform built with **ASP.NET Core 9 MVC**, **Entity Framework Core** (SQLite), and **Bootstrap 5**. Authentication uses server-side sessions (no JWT in localStorage). The app runs on **port 5121**.

- **Repo:** `/home/andy/Documents/Repos/BidByBits`
- **Project file:** `BidByBits/BidByBits.csproj`
- **Build command:** `dotnet build BidByBits/BidByBits.csproj`
- **Run command:** `bash /tmp/start_server.sh` (starts on port 5121)
- **Branch for frontend work:** `feat/frontend`

## Your Territory (What You Own)

**All `.cshtml` view files under `BidByBits/Views/`:**
```
BidByBits/Views/
├── Auth/          Login.cshtml, Register.cshtml
├── Dashboard/     MyItems.cshtml
├── Items/         Detail.cshtml, Browse.cshtml, Create.cshtml (if exists)
└── Shared/        _Layout.cshtml, _NavPartial.cshtml, Error.cshtml
```

**Static assets:** `BidByBits/wwwroot/css/`, `BidByBits/wwwroot/js/`, `BidByBits/wwwroot/images/`

## My Territory (What I Own — Do Not Modify These)

- `Controllers/` — all controller logic
- `Services/` — business logic layer
- `Models/` — entity and DTO classes
- `Data/` — DbContext, migrations
- `Middleware/` — auth middleware
- `Program.cs` — app configuration
- `wwwroot/css/`, `wwwroot/js/` — I manage these

**If you need to add a new controller, service, model, or database migration, tell me (the backend model) instead of doing it yourself.**

## Current State (What's Working)

| Page | Status | Notes |
|------|--------|-------|
| `/auth/login` | Working | Session-based login, CSRF protected |
| `/auth/register` | Working | Creates Buyer role users |
| `/dashboard/my-items` | Working | Lists logged-in user's items with edit/cancel |
| `/items/browse` | Working | Shows all active items in cards |
| `/items/detail/{id}` | Working | Shows item info, bid history, bid form (if not seller) |
| Home page (`/`) | Partially working | Search box present but not connected to backend yet |

## Design Goals for Frontend Work

### 1. Visual Polish & Consistency
- The current design is functional but basic. Make it feel like a modern marketplace (think eBay, StockX, or Depop).
- Use Bootstrap 5 utilities and custom CSS. Keep the dark/light theme consistent.
- Ensure all pages share the same nav bar, footer, card styles, button styles.

### 2. Navigation & UX Flow
- The top nav should clearly show: logo, Browse, My Items (when logged in), Dashboard (when logged in), Logout (when logged in).
- Show "Log in" and "Register" when not authenticated.
- Breadcrumbs or clear page titles so users always know where they are.

### 3. Item Cards (Browse Page)
Each item card should show:
- Primary image (with placeholder if none)
- Title (truncated to 2 lines)
- Current highest bid OR starting price (if no bids)
- Bid count ("X bids") or "No bids yet"
- Time remaining for auctions (e.g., "3d 5h left") — calculate client-side from `AuctionEnd`
- Condition badge
- Status indicator (Active, Sold, Cancelled)

### 4. Item Detail Page
- Large image area (main image + thumbnails if multiple images)
- Clear pricing: starting price, current bid, time remaining countdown
- Bid form: input field + Place Bid button (only visible to non-sellers who are logged in)
- "Log in to place a bid" message for guests
- Seller info: name, credibility score if available
- Full description, shipping details, return policy
- Bid history table with user, amount, date/time
- Owner actions: Edit Item, Cancel Listing (only visible to item owner)

### 5. Create/Edit Listing Form
- Title, description, category dropdown, condition selector
- Starting price input
- Buy It Now price (optional)
- Auction duration selector or end date picker
- Shipping details and return policy fields
- Image upload area (drag & drop + file picker) — if I add the backend support

### 6. Dashboard / My Items
- Grid of user's items with status badges
- Quick actions: Edit, Cancel, View Details
- Summary stats at top: total items, active listings, sold items, total revenue

### 7. Responsive Design
- Mobile-first approach
- Cards stack vertically on mobile, grid on desktop
- Forms should be usable on all screen sizes
- Navigation collapses to hamburger menu on mobile

## Coding Conventions

### Razor View Syntax
```cshtml
@model BidByBits.Models.ViewModels.SomeViewModel

@section Scripts {
    <script src="~/js/myscript.js"></script>
}
```

### Reading Session Data (Auth State)
```cshtml
@{
    var userId = ViewContext.HttpContext.Session.GetString("UserId");
    var userName = ViewContext.HttpContext.Session.GetString("UserName");
    var isLoggedIn = !string.IsNullOrEmpty(userId);
}
@if (isLoggedIn) {
    <span>Welcome, @userName</span>
}
```

### CSRF Protection
All forms MUST include:
```cshtml
@Html.AntiForgeryToken()
```

### Form Helpers
Use ASP.NET Core Tag Helpers where possible:
```cshtml
<form asp-action="ActionName" method="post">
    <input asp-for="PropertyName" class="form-control" />
    <span asp-validation-for="PropertyName" class="text-danger"></span>
</form>
```

### Model Binding in Views
- Use `@model` directive at the top of each view
- Access model properties via `Model.PropertyName`
- For lists: `@foreach (var item in Model.Items)`
- Enum values: `@if (Model.Status == ItemStatus.Active)` — enums are in `BidByBits.Data.Models`

### CSS Conventions
- Custom styles go in `wwwroot/css/site.css`
- Use Bootstrap 5 classes first, custom CSS only when needed
- Class naming: use BEM-like or descriptive names (`.item-card`, `.bid-form`, `.nav-link-custom`)
- Dark theme elements use dark backgrounds with light text

### JavaScript Conventions
- Scripts go in `wwwroot/js/`
- Use vanilla JS or Bootstrap's JS components
- For countdown timers, calculate from `data-auction-end` attributes on HTML elements
- Avoid jQuery unless Bootstrap requires it (Bootstrap 5 is vanilla JS)

## Key Models (For Reference When Building Views)

### Item
- `Id`, `Title` (max 80), `Description` (ntext), `Type` (Auction/FixedPrice)
- `StartPrice`, `BuyItNowPrice` (nullable), `ReservePrice` (nullable)
- `CurrentHighestBid`, `BidCount`
- `Status` (Active, Sold, Cancelled), `Condition` (New/Like New/Good/Fair)
- `CategoryId`, `OwnerId`
- `AuctionStart`, `AuctionEnd` (for auctions)
- `Duration` (enum: 1day, 3days, 7days, etc.)
- `PrimaryImageUrl`, `ShippingType`, `ShippingCost`, `FreeShipping`
- `ReturnPolicy`, `ReturnDays`
- `CreatedAt`, `UpdatedAt`

### Bid
- `Id`, `ItemId`, `UserId` (bidder), `BuyerId` (alias for UserId)
- `Amount`, `PlacedAt`

### User
- `Id`, `Email`, `PasswordHash`, `DisplayName`
- `Role` (Admin/Buyer/Seller — actually Buyer and Seller are the same role enum value)
- `CreatedAt`

### Category
- `Id`, `Name`, `ParentId`, `Parent` (navigation), `SubCategories` (collection)

## Collaboration Rules With Backend Model (Me)

1. **Do NOT modify** any file outside `Views/` and `wwwroot/images/`
2. If you need a new model property, controller action, or API endpoint — describe what you need in your commit message or tell me directly
3. If a view references a model property that doesn't exist — flag it to me, don't create the model yourself
4. When you add CSS/JS that's needed by backend logic (e.g., a countdown timer that needs data attributes), document what data attributes you expect
5. Commit your changes frequently with clear messages so I can review and test

## Testing Your Changes

After making view changes:
1. Build to verify no Razor errors: `dotnet build BidByBits/BidByBits.csproj`
2. Restart server if needed: kill port 5121 process, run `bash /tmp/start_server.sh`
3. Test in browser at `http://localhost:5121`
4. Verify all pages load without errors (check browser console for JS errors)

## What NOT to Do

- Don't change authentication logic or session handling
- Don't add new database tables or migrations
- Don't modify controller actions or service methods
- Don't use external CSS frameworks beyond Bootstrap 5 (no Tailwind, no Material UI)
- Don't add client-side auth (localStorage tokens, Bearer headers) — auth is server-side session only

## Suggested Starting Points

1. **Browse page** — improve item cards layout, add filters that actually work visually
2. **Detail page** — better image gallery, countdown timer, bid form styling
3. **Dashboard** — stats cards, better item grid
4. **Create listing form** — polish the form UX, add visual feedback
5. **Home page** — hero section, featured items carousel, how-it-works section
6. **Error pages** — custom 404, 500 pages that match the theme

## Questions to Ask Yourself

- Does this page feel like a modern marketplace?
- Is the navigation clear and consistent across all pages?
- Are form inputs easy to use on mobile?
- Do users know what action to take next on each page?
- Is the pricing/bidding information immediately visible?

---

**Last updated:** 2026-11-29
**Backend model status:** Working on search/filtering + Buy Now flow on `feat/backend` branch.
