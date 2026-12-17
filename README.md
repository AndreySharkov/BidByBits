# Bid By Bits

Web application for online auctions and selling of collectibles and second-hand items in Bulgaria.

## Overview

Bid By Bits bridges the gap between traditional second-hand trading and modern e-commerce security. Built on .NET 10 and ASP.NET MVC, it provides a transparent and accountable marketplace for both casual sellers and dedicated collectors.

### Two Selling Options
- **Auction** — Set a date, start price, and let buyers bid in real-time
- **Fixed Price / Best Offer** — Sell at a set price or accept the best offer

### Buyer & Seller Protection
- **Credibility Scoring** — Buyers see seller ratings (1-5 stars) before purchasing
- **Delivery Tracking** — Every order is tracked: paid, shipped, delivered, or refused
- **Refusal Logging** — If a buyer refuses delivery, it's logged and affects their reputation
- **Proof Submission** — Buyers can submit proof of return delivery to resolve disputes

## Tech Stack

- **Backend:** C# / .NET 10 / ASP.NET Core MVC
- **Data:** Entity Framework Core + SQLite (dev) / SQL Server (production)
- **Frontend:** Razor Views + Tailwind CSS v4 + daisyUI 5 (single `bbb` theme; Bootstrap and jQuery removed)
- **Version Control:** Git + GitHub

## Implemented Features

| Feature | Status |
|---------|--------|
| User registration & authentication (sessions, buyer/seller roles) | Done |
| Item listing (auction & fixed price) | Done |
| Bidding system (concurrency-safe, reserve price, best offer) | Done |
| Order & delivery tracking (ship → deliver → refuse flows) | Done |
| Seller credibility ratings (1–5 stars + comments) | Done |
| Refusal logging & proof submission | Done |
| BG/EN localization (UI, validation, enum labels) | Done |
| REST API (`/api/items`) with JWT | Done |
| Admin panel | Phase 2 |

## Project Structure

```
BidByBits/
├── BidByBits.Data/          # Domain models, DbContext, migrations, .resx resources
│   ├── Models/              # User, Item, Bid, Order, Rating, etc.
│   └── Resources/           # SharedResource.resx (BG) + SharedResource.en.resx (EN)
├── BidByBits.Services/      # Business logic (Auth, Items, Bids, Orders, Seeding)
├── BidByBits/               # Web Application (MVC)
│   ├── Controllers/
│   ├── Views/               # Razor views (Tailwind + daisyUI)
│   ├── Middleware/          # JWT auth middleware
│   └── wwwroot/
│       ├── css/app.input.css   # Tailwind v4 entry (theme + design system)
│       ├── css/app.css         # Generated — committed, rebuild with `npm run build`
│       └── js/site.js          # Toasts, countdowns, lightbox, bid hints
├── BidByBits.Tests/         # xUnit integration tests (SQLite test host)
├── package.json             # Tailwind CSS CLI + daisyUI build pipeline
└── docs/                    # Documentation
    ├── DB_SCHEMA.md         # Database design
    └── PROJECT_DOCS.md      # Full project documentation
```

## Getting Started

```bash
# Restore packages
dotnet restore

# Build
dotnet build

# Run (creates SQLite database automatically)
dotnet run --project BidByBits/BidByBits.csproj
```

The compiled stylesheet `wwwroot/css/app.css` is committed, so no Node.js
toolchain is needed to run the app. To change styles, edit
`BidByBits/wwwroot/css/app.input.css` and rebuild the CSS:

```bash
npm install        # once
npm run build      # app.input.css → app.css (or: npm run watch)
```

## Documentation & Links

- **GitHub Repository:** https://github.com/AndreySharkov/BidByBits
- **Full Project Docs:** [docs/PROJECT_DOCS.md](docs/PROJECT_DOCS.md)
- **Database Schema:** [docs/DB_SCHEMA.md](docs/DB_SCHEMA.md)

## License

Private — Diploma project.
