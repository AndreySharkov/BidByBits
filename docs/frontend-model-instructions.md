# Frontend Model Instructions — BidByBits ASP.NET Core MVC

## Project Overview

BidByBits is a bid-and-buy marketplace platform built with **ASP.NET Core 10 MVC**,
**Entity Framework Core** (SQLite), **Tailwind CSS v4 + daisyUI 5**, and vanilla
JavaScript. Authentication uses server-side sessions (JWT is only used by the REST
API). The app runs on **port 5121**.

- **Repo:** `/home/andy/Documents/Repos/BidByBits`
- **Project file:** `BidByBits/BidByBits.csproj`
- **Build command:** `dotnet build BidByBits.sln`
- **Run command:** `dotnet run --project BidByBits/BidByBits.csproj`
- **CSS build:** `npm run build` (repo root) — `BidByBits/wwwroot/css/app.input.css` → `app.css`

Bootstrap and jQuery have been **removed completely**. Do not reintroduce them.

## Your Territory (What You Own)

**All `.cshtml` view files under `BidByBits/Views/`** (22 page views, all migrated to
the Tailwind/daisyUI design system):
```
BidByBits/Views/
├── Auth/          Login, Register, ForgotPassword
├── Bids/          PlaceBid
├── Dashboard/     MyItems (the SoldItems action reuses this view)
├── Home/          Index, Help, Terms, Privacy
├── Items/         Browse, Detail, Create, Edit
├── Orders/        MyOrders, OrderDetail, ConfirmPurchase, SellerOrders, RefuseOrder
├── UserProfile/   Me, View, Edit
└── Shared/        _Layout.cshtml, Error.cshtml
```

**Static assets:** `BidByBits/wwwroot/css/app.input.css` (source),
`wwwroot/css/app.css` (generated), `wwwroot/js/site.js`.

## My Territory (What I Own — Do Not Modify These)

- `Controllers/` — all controller logic
- `Services/` (BidByBits.Services) — business logic layer
- `Models/` — entity, DTO and view-model classes
- `Data/` — DbContext, migrations, `.resx` resources
- `Middleware/` — auth middleware
- `Program.cs` — app configuration
- `BidByBits.Tests/` — integration tests

**If you need a new controller, service, model, view-model property, or database
migration, tell me (the backend model) instead of doing it yourself.**

## Current State (What's Working)

Everything below is verified end-to-end (69-check HTTP E2E suite + 29 xUnit
integration tests):

| Page | Status |
|------|--------|
| Home (`/`) | Working — search box wired to Browse |
| `/Auth/*` (login, register, forgot password) | Working — sessions, antiforgery |
| `/Items/Browse` | Working — category/condition/type filters, search |
| `/Items/Detail/{id}` | Working — gallery + lightbox, countdown, bid modal + hints, bid history, buy-now |
| `/Items/Create`, `/Items/Edit/{id}` | Working — auction/fixed-price toggles, category datalist sync, shipping/return conditionals |
| `/Dashboard/MyItems`, `/Dashboard/SoldItems` | Working — status pills, cancel/refuse flows |
| `/Orders/*` | Working — checkout, ship, deliver, refuse |
| `/UserProfile/Me|View/{id}|Edit` | Working — rating modal, profile edit |
| `Home/Help`, `Terms`, `Privacy`, styled 404 | Working |
| BG/EN language switch | Working — full resx parity (596/596 keys) |

## Design System (Tailwind CSS v4 + daisyUI 5)

### Build pipeline

- `app.input.css` is the single source. It imports Tailwind, scans
  `../../Views` and `../js` for class names, loads the daisyUI plugin with
  built-in themes disabled, and defines the one custom theme **`bbb`**
  (indigo-600 primary, amber secondary/CTA, light neutral canvas, Inter font).
- `npm run build` regenerates `wwwroot/css/app.css` (committed, so the app runs
  without Node). Use `npm run watch` while developing styles.
- **Never hand-edit `app.css`** — edit `app.input.css` and rebuild.

### Component rules

- Use **daisyUI classes** for components: `btn btn-primary`, `card`, `badge`,
  `navbar`, `drawer`, `modal` (CSS-only `modal-toggle` checkbox pattern),
  `table`, `alert`, `join`, `divider`, `breadcrumbs`, `dropdown`, `toggle`,
  `radio`, `select`, `input`, `loading`, `skeleton`, `stats`.
- Use **Tailwind utilities** for layout/spacing/typography.
- The `@layer components` block in `app.input.css` holds the few shared or
  JS-contract primitives: `.icon`/`.icon-sm|md|lg` (inline SVG), `.item-card`
  family, `countdown-*`, `lightbox-*`, `bid-hints`, `upload-zone(.dragover)`,
  `status-*` pills, `filter-*`, `empty-state`, `avatar-circle`, `toast`
  animations. Reuse these instead of inventing new one-off classes.
- daisyUI 5 notes: no `file-input-bordered` (modifier removed in v5); `group`
  is a marker class and cannot be `@apply`'d — use descendant hover rules.
- Primary actions: `btn-primary` (indigo). Money/CTA emphasis: amber
  (`btn-secondary` / `text-amber-600`). Destructive: `btn-error`/`btn-outline-error`.

### JavaScript contracts (`wwwroot/js/site.js`)

Vanilla JS only — no jQuery. Shared contracts:

- **Toasts:** `showToast(message, type)` — daisyUI `.toast` container created on
  demand; `.removing` class animates out.
- **Countdowns:** elements with `[data-time-left-seconds]` or
  `[data-auction-end]` (ISO date) are rendered live with localized labels from
  `data-label-*` attributes.
- **Lightbox:** ids `lightbox-overlay`, `lightbox-img` on Detail.
- **Bid hints:** `setupBidHints(inputId, minBid, containerId)` renders min-bid
  chips into the container; bid inputs use `id="bidAmount"`.
- **Modals:** prefer daisyUI CSS-only modals (`modal-toggle` checkbox +
  `<label class="modal-backdrop">`); only use JS modal init when a library
  requires it.

### Localization rules (hard requirement)

- Every user-visible string goes through `@Localizer["Key"]`
  (`IHtmlLocalizer<SharedResource>`).
- New keys must be added to **both** `BidByBits.Data/Resources/SharedResource.resx`
  and `SharedResource.en.resx` — keep the key sets identical (currently 596/596).
- Enum option labels must never be raw `ToString()`: use
  `EnumResourceKeys` (`BidByBits/Models/EnumResourceKeys.cs`) — it maps
  Condition/ShippingType/ReturnPolicy/CostResponsible/ItemStatus to resx keys.
  Add a mapper there if you introduce a new enum-driven select.

### Forms

- Keep ASP.NET Core tag helpers on every bound field (`asp-for`,
  `asp-validation-for`, `@Html.AntiForgeryToken()`) — values must survive
  validation re-render.
- Validation is DataAnnotations + HTML5 native (no jQuery Validate).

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
    var isLoggedIn = !string.IsNullOrEmpty(userId);
}
```

### Form Helpers
```cshtml
<form asp-action="ActionName" method="post">
    @Html.AntiForgeryToken()
    <input asp-for="PropertyName" class="input w-full" />
    <span asp-validation-for="PropertyName" class="text-error text-xs"></span>
</form>
```

### Enum selects
```cshtml
@foreach (var val in Enum.GetValues<BidByBits.Data.Models.ShippingType>())
{
    <option value="@val" selected="@(Model?.ShippingType == val)">
        @Localizer[EnumResourceKeys.ShippingType(val)]
    </option>
}
```

## Testing Your Changes

After making view/CSS changes:
1. `dotnet build BidByBits.sln` — verify no Razor errors.
2. If you touched `app.input.css`: `npm run build`, then confirm `app.css` changed.
3. Restart the server (views compile into the assembly): kill the process on
   port 5121, then `dotnet run --project BidByBits/BidByBits.csproj`.
4. Test at `http://localhost:5121`; check the browser console for JS errors.
5. For anything touching forms/state: run the E2E suite
   (`bash /tmp/opencode/e2e.sh` — 69 checks) and `dotnet test BidByBits.sln`.

## What NOT to Do

- Don't reintroduce Bootstrap, jQuery, or any other CSS framework.
- Don't hand-edit `wwwroot/css/app.css`, `bin/`, `obj/`, or generated migrations.
- Don't add a second daisyUI theme or hardcoded hex colors where theme tokens exist.
- Don't add user-visible strings without adding the key to **both** resx files.
- Don't change authentication logic, controllers, services, or add migrations
  yourself — ask the backend model.
- Don't add client-side auth (localStorage tokens, Bearer headers) — auth is
  server-side session only.

## Questions to Ask Yourself

- Does this page feel like a modern marketplace (eBay/StockX tier)?
- Is every string localized in both BG and EN?
- Do form values survive a validation re-render?
- Are countdowns, toasts and modals using the shared site.js/daisyUI contracts?
- Is the pricing/bidding information immediately visible on every page?

---

**Last updated:** 2026-12-17
**Status:** Redesign complete — all 22 views on Tailwind CSS v4 + daisyUI 5;
build 0 errors, 29/29 tests, 69/69 E2E checks passing.
