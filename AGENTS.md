# BidByBits — working agreement

Bulgarian auction/classifieds marketplace. .NET 10 / ASP.NET Core MVC / Razor
views / Bootstrap 5 / EF Core + SQLite (dev) / xUnit. UI is localized
(Bulgarian default, English secondary).

Solution `BidByBits.sln`, four projects:
`BidByBits` (controllers, views, middleware, `Program.cs`),
`BidByBits.Data` (DbContext, models, DTOs, migrations, `.resx`),
`BidByBits.Services` (Auth, Items, Bids, Orders, Seeding),
`BidByBits.Tests` (`BidByBitsIntegrationTests.cs`, SQLite test host).

## Loop breaker — read this first

- **Never run the same command with the same arguments more than twice.**
  If the output is unchanged, stop and write the conclusion.
- Before investigating, state **one hypothesis** and **one command** that tests
  it. After at most **3 investigation commands**, decide and act.
- Record an established fact once (file, line, commit, output). Do not
  re-verify it. Inspect the working tree before `git show`.
- If you catch yourself repeating a command or re-reading the same file, stop,
  summarize what you know, and change approach.
- If 10 steps pass with no file change and no new test result, stop and report
  **blocked** with what you know.

## Loop — do not skip

1. Restate the request as acceptance criteria.
2. Implement the smallest complete fix.
3. `dotnet build BidByBits.sln` then `dotnet test BidByBits.sln`.
4. Schema changed? Add a migration and re-run tests.
5. `dotnet run --project BidByBits/BidByBits.csproj` and check the affected
   routes (http profile: `http://localhost:5121`).
6. Review the diff for missing states, TODOs, broken links, 500s, resx gaps.
7. Repeat 3–6 until build and tests pass.

## Definition of done

- `dotnet build BidByBits.sln` → 0 errors.
- `dotnet test BidByBits.sln` → all tests pass except known pre-existing ones.
- Affected routes render / return the expected status.
- No TODOs, placeholders, or fake data in changed files.
- New UI strings added to **both** `SharedResource.resx` and
  `SharedResource.en.resx` (`BidByBits.Data/Resources/`).

## Verify commands

```bash
cd /home/andy/Documents/Repos/BidByBits
dotnet build BidByBits.sln
dotnet test BidByBits.sln
dotnet test BidByBits.sln --filter "FullyQualifiedName~GetUserItems"
dotnet run --project BidByBits/BidByBits.csproj
dotnet ef migrations add <Name> --project BidByBits.Data --startup-project BidByBits
```

## Debugging a mass failure

When every test fails at once, read the **first exception and its stack trace**.
Fix the shared startup path first (`Program.cs`, seeders, migrations), then
re-run before touching individual tests. Do not start from a single test's
assertion when the failure count equals the total.

## Conventions

- One interface per service (`IItemService.cs` / `ItemService.cs` in the same
  folder); register it in `Program.cs`.
- DTOs in `BidByBits.Data/Models/Dtos`; EF models in `BidByBits.Data/Models`;
  view models in `BidByBits/Models/ViewModels`.
- Controllers are thin; business logic belongs in `BidByBits.Services`.
- Auth changes go through `BidByBits/Middleware/JwtAuthMiddleware.cs` and the
  JWT bearer setup in `Program.cs`.
- Dev DB is `bidbybits.db` (SQLite). Dev JWT keys are generated per process, so
  tokens do not survive an app restart.
- Never hand-edit `bin/`, `obj/`, or `.Designer.cs` migration files.

## Known state (2026-12-13)

`dotnet test BidByBits.sln` → 27 passed, 1 failed:
`BidByBitsIntegrationTests.GetUserItems_Returns200AndPagedResult`.
Treat it as pre-existing; do not chase it unless it is the task.
