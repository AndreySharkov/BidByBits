# WORKFLOW_STATE — shared source of truth

> **Every agent reads this file before acting and updates it after every
> milestone.** It is the single source of truth for the current task.
> Agent-to-agent messages (subagent reports, mesh messages) reference it
> instead of duplicating context. Do not overwrite the other agent's
> sections — append or edit only your own rows.

## Current task

- **Goal:** Search placement + three-tier category taxonomy with name-based
  auto-categorization + backend consistency sweep.
  1. Home page: header search bar removed **on the home page only**; the hero
     search field on the main page is the single search entry there.
  2. Categories rebuilt into a proper three-tier tree (root → sub →
     sub-sub), idempotent seeder that preserves existing category IDs;
     items auto-suggest a category from the product name (keyword scoring,
     `Keywords` column on `Category`), Create page prefills the category
     select unless the user touched it.
  3. Backend inconsistency fixes: home live-lot/active-count computed from
     newest-8 only; flat category list ordering/path.
- **Acceptance criteria:**
  1. `GET /` has hero search, no header search; other pages keep header search.
  2. Category tree is 3 tiers deep; dev items keep their categories;
     re-running the seeder is a no-op (idempotent).
  3. `GET /api/items/suggest-category?q=…` returns a sensible category for
     typical titles; Create page auto-fills it; user edits win.
  4. `dotnet build` 0 errors; `dotnet test` all pass (baseline now 41/41);
     reviewer returns `BLOCKING: no`.
- **Status:** `done` — reviewer verdict BLOCKING: no; all 6 findings fixed;
  42/42 tests; committing in chunks now.
- **Claimed by:** builder (primary session; reviewer subagent
  `ses_d62d55beaffednh298GrM7hAz0` completed the dropdown review)
- **Last updated:** 2026-12-22 — round closed: search placement + three-tier
  taxonomy + auto-categorization reviewed (BLOCKING: no), findings fixed,
  tests 42/42. Sweep next (candidates below).

## File ownership

The workflow is **one writer + one read-only reviewer**. Ownership prevents
two agents editing the same checkout concurrently.

| Owner | May write | Notes |
|---|---|---|
| `builder` (primary, Qwen4 @ :9931) | everything under the four projects + `WORKFLOW_STATE.md` | the only code writer |
| `reviewer` (Qwen4 Abliterated @ :9932) | `WORKFLOW_STATE.md` status section only | read-only on all source |
| mesh peer session | only what the task explicitly assigns it | must not overlap `builder`'s files; record it here when claimed |

Rule: before writing any file, check this table. If another agent owns it,
message the owner instead of editing.

## API / data contracts

- REST API: `/api/items` with JWT (see `docs/PROJECT_DOCS.md`).
- Dev DB: `bidbybits.db` (SQLite). Schema changes require an EF migration:
  `dotnet ef migrations add <Name> --project BidByBits.Data --startup-project BidByBits`.
- UI strings must exist in **both** `BidByBits.Data/Resources/SharedResource.resx`
  (BG) and `SharedResource.en.resx` (EN).
- Verification commands: see `AGENTS.md` → "Verify commands".

## Status log (newest first)

| Date | Agent | Milestone / evidence |
|---|---|---|
| 2026-12-22 | reviewer | Verdict on taxonomy + search round: **BLOCKING: no**. Verified by hand: seeder spec 8/32/95=135, resx 606/606, 41 test cases, `Ok(null)`→204 documented MVC behavior; culture-safe scoring (ToLowerInvariant/Ordinal), DFS cycle guard, no `Html.Raw` on `Path`, XSS-free auto-fill JS, literal `suggest-category` route beats `{id}`, name-resolved test IDs. 6 non-blocking findings — all fixed by builder same round: (1) stale in-flight fetch race → monotonic request seq in Create.cshtml; (2) stale "detected from title" hint after manual change → hidden on widget pointerdown/keydown + trusted `change`; (3) CategorySeeder comment corrected (off-spec categories keep rendering); (4) in-memory `OrderBy(c => c.Name)` → `StringComparer.Ordinal` (×3); (5) `GetCategoryTreeAsync` cycle safety net (trapped nodes surfaced as detached roots) + new regression test `CategoryTree_HandCraftedParentCycle_StillSurfacedByTreeAndFlat`; (6) test count corrected below. After fixes: build 0 errors, tests **42/42**, probe re-run green (autofill applies, hint hides on touch, no JS errors). |
| 2026-12-22 | builder | Search placement + three-tier taxonomy + name-based auto-categorization implemented. Home: exactly 1 `role="search"` (hero, type filter in `<bbb-select>`), header+drawer search suppressed via `isHomePage`; Browse keeps 2. Taxonomy: 135 categories (8 roots/32 subs/95 sub-subs), idempotent upsert seeder on (Name, ParentId), dev items 1–3 & 83–91 keep category IDs; `Category.Keywords` + migration `20261222102930_AddCategoryKeywords` applied to dev DB. `GetAllCategoriesFlatAsync` DFS + `Path`; `SuggestCategoryAsync` (phrase +4/word +3/name-exact +3/prefix +2/depth, threshold 3) at `GET /api/items/suggest-category` (204 on no match). Create page: required `<bbb-select>` with full paths + 450 ms debounced auto-fill, user-touch-wins; resx 606/606 parity. Home highlights from new `GetHomeHighlightsAsync`. Tests **42/42** (11 new; incl. the cycle-safety-net regression test added during review). Headless probes: hero search binds q+type; "Canon EOS Mirrorless Camera" → `Electronics > Cameras & Photo > DSLR & Mirrorless Cameras`; touch-wins holds; hint hides on user touch; no JS errors. Sweep candidates left for next round: OrderDetail date format, seller-cancel-with-bids, unreachable `OrderStatus.Completed`, NU1902/NU1903, MyOrders pagination, forgot-password delivery. |
| 2026-12-22 | builder | Reviewer verdict on dropdown round: BLOCKING yes (required-empty guard dead in Blink — `invalid` fires, `submit` never). Fixed in `0ace263`: `invalid`-event interception + a11y fixes (aria-describedby, arrow-open closed dropdown, disabled options, outside-click focus). Headless probe: empty required select → localized error, focus on trigger, no "not focusable" warning; full create flow → `/Items/Detail/92` (item cleaned up after). Tests 31/31. |
| 2026-12-22 | setup | Two-agent workflow configured (builder + reviewer, mesh installed). Baseline: build clean, 31/31 integration tests passing (AGENTS.md known state, 22.12.2026); 69/69 E2E (docs/STATUS.md, 17.12.2026). |

## Known issues / blockers

- *(none open)*

## Definition of done (per task)

- `dotnet build BidByBits.sln` → 0 errors.
- `dotnet test BidByBits.sln` → all tests pass (baseline: 41/41 as of 2026-12-22).
- Affected routes verified (`http://localhost:5121`).
- Reviewer returned `BLOCKING: no`.
- This file updated: status `done`, evidence recorded above.