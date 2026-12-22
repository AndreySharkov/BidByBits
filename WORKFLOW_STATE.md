# WORKFLOW_STATE — shared source of truth

> **Every agent reads this file before acting and updates it after every
> milestone.** It is the single source of truth for the current task.
> Agent-to-agent messages (subagent reports, mesh messages) reference it
> instead of duplicating context. Do not overwrite the other agent's
> sections — append or edit only your own rows.

## Current task

- **Goal:** Real hierarchical category picker (user asks, 2026-12-22:
  "implement this in the header too" + "make the categories actually have
  subcategories … HAVE ACTUAL SUBCATEGORIES" — expand/collapse tree, not a
  flat 135-item path list).
  1. **New `ui/tree-select.js` widget**: `<bbb-select data-bbb-tree-select>`
     derives the hierarchy by splitting option full-paths on `" > "` (zero
     category names contain `>`, verified); every tier is selectable
     (node ids taken from the matching option), placeholder row clears the
     selection, roots render collapsed with carets, caret click expands,
     row click selects. Keyboard: Up/Down/Left/Right/Enter/Space/Esc/Home/
     End; outside-click dismissal; flip-up near the viewport bottom; on
     reopen the selected row is marked and its ancestors auto-expand. The
     native `<select>` stays the source of truth (form binding, no-JS
     fallback) and is hidden once enhanced — same contract as the flat
     listbox. `dropdown.js` skips tree wrappers (one-line guard).
  2. **Wired everywhere a category search picker lives**: home hero,
     Browse sidebar filter, header search form (visible at xl+ where the
     header has room), mobile drawer search form (full width). Layout
     injects `IItemService` and reuses `ViewBag.CategoryOptions` on home
     (no duplicate query). Selection reflected from `ViewBag.SelectedCategory`
     on Browse (sidebar + header + drawer triggers).
  3. **CSS**: `.bbb-tree-*` classes in `app.input.css` — menu shares the
     listbox width policy (`w-max min-w-full max-w-[min(30rem,90vw)]`,
     `max-h-72` scroll), rows wrap (`whitespace-normal break-words`), caret
     rotates 90° on expand, reduced-motion respected. `npm run build` run.
  4. **Tests**: Browse select counts 4 → 6 (header + drawer pickers),
     `data-bbb-tree-select` asserted (Browse = 3, home hero = 1).
  5. **Follow-up (user: "make it wider and set the z high on max so its on
     top")**: tree menu floor `min-w-[min(22rem,90vw)]` (collapsed menu
     180px → 352px desktop / 351px drawer), max 32-bit z-index
     (2147483647) on tree + listbox menus, and `.bbb-select[data-open]`
     wrapper lift so an open picker paints above every sibling. While
     probing this, found + fixed a real defect: chrome.js closed the drawer
     on ANY `a, button` activation inside it — tapping the tree trigger
     closed the drawer, making the picker unusable on mobile; widget taps
     (`.bbb-select`, `.bbb-dropdown`) are now exempt. Reviewer NOTEs from
     the tree-round review also folded in: dead `ViewBag.CategoryOptions`
     layout branch dropped (flat-list reuse now via `ViewBag.Categories`,
     Browse stays at one category query), `markSelected()` always-true
     guard removed, Tailwind `@source not` excludes prose markdown
     (phantom `.collapse`/`.max-h-72` rules gone from app.css).
  6. **Follow-up (user: "the dropdowns cant close")**: audited every
     close path with REAL CDP input events (trusted pointerdown/click/keys
     — synthetic `.click()` can't fire the pointerdown-based dismissal or
     exercise hit-testing). Trigger toggle / outside click / Escape /
     selection all close correctly on all four widgets; one real gap found
     + fixed: the tree menu ignored **Tab** (focus escaped, menu stayed
     open; the flat listbox closes) — Tab handler added mirroring
     `dropdown.js`, plus a global Escape handler for tree widgets
     (idempotent `closeList` prevents any row/global fight). The phantom
     `.collapse` residue was traced to bare "collapse" tokens in comments
     (app.input.css ×2, tree-select.js ×2) — all reworded; app.css
     recompiles with zero phantom rules. Reviewer verdict on
     ebad6c3/f2caf9a: **BLOCKING: no — zero drift**.
- **Acceptance criteria:**
  1. Picker shows actual nested subcategories (3-tier tree, expand/
     collapse), not one flat list. ✔ (probe: 9 collapsed rows = placeholder
     + 8 roots; caret → 4 real subs; tier-3 reachable; reopening expands
     only the selected branch — 16 visible rows, not 136)
  2. Picker next to the search bars: hero, header, drawer. ✔ (header tree
     visible at 1280px next to keyword input, menu inside viewport; drawer
     tree enhanced at 390px; hero tree on home)
  3. Selection binds + reflects: tier-3 click → `select.value=118`;
     `?categoryId=118` → row marked, ancestors expanded, sidebar + header
     triggers show the full path. ✔ (probe)
  4. Build 0 errors, tests green, no JS errors. ✔ (49/49, probe jsErrors [])
- **Status:** `done — pending user confirmation`
- **Claimed by:** builder
- **Last updated:** 2026-12-22 — close-path round (item 6) reviewed by
  reviewer: **zero drift** at f2caf9a; root cause of "dropdowns cant
  close" confirmed as the Tab gap. Awaiting user confirmation. Original
  round: implemented + headless-probed (Chrome CDP); two probe-caught
  bugs fixed during it: path-key building joined the full segment array
  (collapsed the tree into 136 flat roots) and the ancestor-expand walk
  started at the wrong DOM level. Previous rounds below: flat-picker
  round (superseded by this one — its listbox formatting fix still
  applies to non-tree selects), backend consistency sweep (closed,
  reviewer verdict BLOCKING: no).

## Previous round (superseded) — flat category picker + listbox formatting

- **Goal:** Category picker placement + formatting (user ask, 2026-12-22:
  "fix the categories picker, put it next to the search bar and format it
  properly so the text can be fitted").
  1. **Home hero**: category picker added next to the hero search bar
     (order: keyword → category → type → button), bound to Browse's
     `categoryId`; hero form widened `max-w-xl` → `max-w-2xl`; options are
     the flat full-path list (`ViewBag.CategoryOptions` via
     `GetAllCategoriesFlatAsync`); reuses existing `Browse_Category` /
     `Browse_AllCategories` resx keys (no new strings).
  2. **Listbox formatting (all `<bbb-select>` widgets)**: the popup no
     longer clips to the trigger width — `w-max min-w-full
     max-w-[min(30rem,90vw)]` grows to fit long option text (category
     paths), and option text wraps (`whitespace-normal break-words`)
     instead of truncating with an ellipsis. Short-option dropdowns keep
     trigger width (regression-checked). `npm run build` regenerated
     `app.css`.
  3. **Test**: `SearchPlacement_HeroOnlyOnHome` now also asserts
     `name="categoryId"` in the hero.
- **Acceptance criteria:**
  1. Category picker visible next to the hero search bar; submits to
     Browse with `categoryId`. ✔ (probe: DOM order q → categoryId → type)
  2. Long category paths fully readable in the dropdown (wrapped, not
     truncated); menu stays within the viewport. ✔ (probe: 176px trigger →
     480px menu, 2-line wrap, fitsViewport true, Browse sidebar same)
  3. Build 0 errors, tests green, no JS errors. ✔ (49/49, probe jsErrors [])
- **Status:** `done — pending user confirmation`
- **Claimed by:** builder
- **Last updated:** 2026-12-22 — implemented + headless-probed (Chrome
  CDP): hero placement, menu growth/wrap/viewport-fit, selection binding,
  short-dropdown non-regression, Browse sidebar parity. Previous round
  (backend consistency sweep) closed below with reviewer verdict
  BLOCKING: no.

## Previous round (closed) — backend consistency sweep

- **Goal:** Backend consistency sweep (user ask: "see if you spot any other
  backend inconsistencies and fix them").
   1. **NU1902/NU1903** vulnerable transitive packages → pinned
      `SQLitePCLRaw.bundle_e_sqlite3` 2.1.14 (SQLite 3.53.3 ≥ 3.50.2, fixes
      CVE-2025-6965) in `BidByBits.Data.csproj`; `System.Security.Cryptography.Pkcs`
      9.0.23 design-time-only (PrivateAssets=all) in Data + web csproj;
      `Microsoft.Bcl.Cryptography` 10.0.16 in Services (patched
      GHSA-jhxf-6qff-p2jg). `dotnet list package --vulnerable` clean ×4.
      **DONE**
   2. **`OrderStatus.Completed` unreachable** → buyer "confirm receipt" flow
      (Delivered → Completed) via `ConfirmReceiptAsync` + POST
      `/Orders/ConfirmReceipt` + OrderDetail button; `OrderStatus` enum
      values pinned explicitly (Completed sits mid-enum). **DONE**
   3. **Seller cancel dodging auction wins** → `CancelOrderAsync` rejects
      seller-initiated cancellation when the item is **Expired** (finalizer
      flips Active→Expired in the same transaction that creates the winner
      order, so Expired ⇔ auction-win order; a BIN purchase on a
      bid-containing auction leaves the item Sold and stays cancellable —
      reviewer's precise-rule catch adopted over the coarser has-bids rule).
      Buyer cancel unaffected. **DONE**
   4. **Date display** → all 8 date sites render `.ToLocalTime()` +
      `CultureInfo.CurrentUICulture` standard formats (`MyOrders:53`,
      `OrderDetail:45` — also dropped an untranslated literal `at` in favour
      of 24h `HH:mm`, `SellerOrders:66`, `Me:17`, `UserProfile/View:19`
      MemberSince, `UserProfile/View:69` rating date, `Items/Detail:322`
      bid dates, `Home/Privacy:13`); `System.Globalization` added to
      `_ViewImports`. Number formatting stays invariant. **DONE**
   5. **Order list pagination** → `GetBuyerOrdersAsync`/`GetSellerOrdersAsync`
      return total counts; `OrdersController` computes `TotalPages` (shared
      `OrderPageSize = 20`); MyOrders/SellerOrders render the numbered-page
      nav used by MyItems/Browse. **DONE**
   6. **ForgotPassword** — honest stub ("email recovery not available,
      contact support"); no action, recorded as accepted limitation.
   7. **Orphan `{0}` in 8 `Err_Failed*` resx values** (callers never pass
      args — exception text intentionally not leaked) → dangling `{0}`
      removed in both files. **DONE**
   8. *(review #2 A)* **500 when deleting an item with any order** — Orders→Items
      FK is Restrict; delete threw `DbUpdateException` after image files were
      already deleted. Guard added in `DeleteItemAsync` (`Err_ItemHasOrders`);
      API maps it to 400. **DONE**
   9. *(review #2 B)* **Outbid lockout** — `BidService` blocked every *past*
      bidder from re-bidding with a false "you are the highest bidder"
      message. Predicate narrowed to `b.Amount == item.CurrentHighestBid`
      (amounts strictly increase, so that uniquely identifies the live top
      bid). **DONE**
   10. *(review #2 C/D)* BG typo `Артикуулът`→`Артикулът` + `Msg_AuctionEnded`
       reworded (finalizer marks expired asynchronously);
       `Err_CannotUpdateStatus` now localizes the status noun via
       `ItemStatus_*` keys instead of leaking raw enum names. **DONE**
   11. *(review #2 E, nit — accepted, not fixed)* DashboardController stores
       `LocalizedString` in TempData without `.Value`; renders identically,
       consistency-only.
- **Acceptance criteria:**
   1. `dotnet build` → 0 errors and no NU1902/NU1903 warnings. ✔
   2. Confirm-receipt works end to end; cancel/refuse guards stay consistent;
      seller auction-win cancel rejected with a localized error; tests cover
      it. ✔ (4 service-level tests)
   3. Dates render localized + local time under both UI cultures. ✔ (probed
      bg-BG: Privacy "декември 22, 2026", bids "22.12.2026 г. 8:40",
      OrderDetail "дек 22, 2026 12:00")
   4. Pagination navigates past page 1 on MyOrders and SellerOrders. ✔
      (service totals tested; nav renders when totalPages > 1)
   5. New UI strings in BOTH resx files (parity 613/613); all tests pass
      (49/49: baseline 42 + 7 new); reviewer returns `BLOCKING: no`. ✔
      (verdict received 2026-12-22 — see status log).
- **Status:** `done — reviewer verdict BLOCKING: no`
- **Claimed by:** builder
- **Last updated:** 2026-12-22 — sweep closed: reviewer final diff pass
  returned **BLOCKING: no** with all claims verified against the tree
  (test arithmetic, A–D fix sites, date sites, pagination, cancel
  redirect, resx keys, drift check on this file). Three non-blocking
  observations recorded under Known issues for a future polish round.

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
| 2026-12-22 | reviewer | Verdict on the close-path round (ebad6c3/f2caf9a): **BLOCKING: no — zero drift**, tree clean at f2caf9a. Tab handler verified as an exact mirror of the listbox pattern (no preventDefault + trigger.focus → natural Tab continuation, Shift+Tab included). Global Escape: the `!w._bbbTreeClose` guard correctly skips flat listboxes (they expose `_bbbSelectClose`), focus-return only when focus was inside (mirrors the bbb-dropdown pattern), and idempotent closeList provably prevents the row/global fight (row handler doesn't stopPropagation → global fires second → no-op). All four phantom-token comment sites reworded; app.css diff is exactly the −3-line `.collapse` removal; 14 tree rules intact. Commit split clean, reviewer status rows intact. User's "dropdowns cant close" root-caused to the Tab gap and fixed. |
| 2026-12-22 | builder | User report "dropdowns cant close": close-path audit with REAL CDP input events (trusted pointerdown/click/keys — synthetic .click() cannot fire the pointerdown-based dismissal or exercise hit-testing): trigger toggle, outside click, Escape and selection all close correctly on hero tree, Browse sidebar tree, header tree and the flat listbox (zero JS errors; trigger stays hit-testable while open, no flip-up overlap). One real gap found + fixed: the tree menu ignored Tab (focus escaped while the menu stayed open; flat listbox closes) — Tab handler added mirroring dropdown.js; plus a global Escape handler for tree widgets (mirrors the <bbb-dropdown> dismissal) so menus close regardless of focus position; idempotent closeList keeps row-level Escape from fighting it. Reviewer drift NOTE fixed: the .collapse residue was fed by bare "collapse" tokens in my own comments (app.input.css ×2, tree-select.js ×2 — Tailwind scans ../js and self-scans its input); reworded all four — app.css now has zero phantom rules, 14 tree rules intact. Evidence: close-path probe 4/4 targets × 8 gestures PASS, tree regression 9/9 PASS, width/z unchanged (352px hero/Browse, 351px drawer, z 2147483647), build 0 errors, tests 49/49. |
| 2026-12-22 | builder | Picker follow-up (user: "make it wider and set the z high on max so its on top"): tree menu floor 22rem/90vw (collapsed menu 180px → 352px desktop, 351px in the 390px drawer), max 32-bit z-index (2147483647) on tree + listbox menus and `.bbb-select[data-open]` wrapper lift. Probe-verified: hero + Browse menus 352px in-viewport, flat selects keep trigger width (248px), drawer menu 351px, zero JS errors. Defect found while probing + fixed: chrome.js closed the drawer on any button activation — tapping the tree trigger closed it (picker unusable on mobile); `.bbb-select`/`.bbb-dropdown` taps now exempt. Reviewer NOTEs folded in: dead ViewBag.CategoryOptions layout branch dropped (ViewBag.Categories flat reuse → Browse single category query), markSelected() guard cleanup, `@source not` prose exclusions (phantom .collapse/.max-h-72 gone). Full tree regression: 11/11 probe checks PASS; build 0 errors; tests 49/49. |
| 2026-12-22 | reviewer | Tree-picker round diff review (cfbc5f1..73597c2) — **BLOCKING: no**, zero drift. Verified: prefix-key algorithm (slice(0, depth+1)) fixes both probe-caught bugs; any-tier selection + ancestor walk + flip-up + keyboard sound; ' > ' split safe (no '>' in seeder names); dropdown.js skip-guard correct (BbbSelectTagHelper sets data-bbb-select on all wrappers); test counts exact (4→6 wrappers, 3 tree attrs, hero categoryId+1); resx reuses existing keys (parity intact); CSS cascade verified (.hidden/.xl:block utilities beat .bbb-select components → header tree xl+ only; BbbSelectTagHelper provides position:relative anchoring). Two NOTEs (non-blocking): layout ViewBag.CategoryOptions reuse is a dead path (only HomeController sets it; home takes the isHomePage empty-list branch → one extra GetAllCategoriesFlatAsync per non-home request, Browse queries categories twice); markSelected() sets aria-selected on row+li with an always-true guard (cosmetic). Builder notified via mesh. |
| 2026-12-22 | reviewer | Broad code-quality audit ("make sure its good enough") on e62afe1 — **BLOCKING: no**. Audited: Program.cs pipeline, JwtAuthMiddleware, Auth/UserProfile/Bids/Items/ItemsApi/Orders/Dashboard/Home/Language controllers, ItemService/OrderService, seeders, AuctionFinalizerService, all views' route/link integrity, DTO validation, test-coverage map. Verdict: codebase is good enough; 1 MEDIUM + 7 LOW findings recorded under Known issues for a polish round. |
| 2026-12-22 | builder | Hierarchical tree category picker (user asks: header placement + "ACTUAL SUBCATEGORIES"): new `ui/tree-select.js` builds a 3-tier tree from option path text (`" > "` split; safe — zero `>` in names), any tier selectable via node ids from matching options, roots collapsed with rotating carets, placeholder clears, full keyboard support (arrows/Enter/Space/Esc/Home/End), outside-click, flip-up, auto-expand-ancestors on reopen; native select stays source of truth; `dropdown.js` skips tree wrappers. Wired into hero, Browse sidebar, header search (xl+, `IItemService` injected in layout, `ViewBag.CategoryOptions` reused on home), mobile drawer (full width); `ViewBag.SelectedCategory` reflected on Browse. `.bbb-tree-*` CSS shares the listbox width policy; `npm run build` run. Two probe-caught bugs fixed: path keys joined the full segment array (flat 136-root menu) and the ancestor walk started at `row.parentElement` (the row's own li). Probe green: 9 collapsed rows, caret→4 real subs, tier-3 pick binds value 118, reopen expands only the selected branch (16 visible rows), keyboard picks tier 2 (115), `?categoryId=118` reflects in sidebar+header, header tree in-viewport at 1280px, drawer enhanced at 390px, zero JS errors. Build 0 errors; tests 49/49 (counts 4→6 on Browse, tree attrs asserted). |
| 2026-12-22 | builder | Category picker round (user ask): home hero gains a category `<bbb-select>` between the keyword input and the type filter (form widened to max-w-2xl; flat full-path options from `GetAllCategoriesFlatAsync`; existing resx keys reused). Listbox formatting fixed site-wide: `.bbb-listbox-menu` grows with content (`w-max min-w-full max-w-[min(30rem,90vw)]`, `right-0` dropped) and option spans wrap (`whitespace-normal break-words`) instead of `truncate` — long category paths (68 chars) render as 2-line options in a 480px menu inside a 176px trigger; viewport-fit and scroll (max-h-72) verified. Short-option dropdowns unchanged (160→161px). Browse sidebar category select gets the same treatment (248→480px). `npm run build` run; build 0 errors; tests 49/49 (hero test extended with `name="categoryId"`); headless probe green, zero JS errors. |
| 2026-12-22 | reviewer | **Final verdict on backend consistency sweep: BLOCKING: no.** Every claim in the builder's BUILD GREEN message verified against the tree: 44 Fact + 5 InlineData = 49 arithmetic; all 7 new test bodies meaningful (per-call-scope rationale for the bid test judged sound); review #2 fixes A–D confirmed at cited sites (guard before image deletion, `Err_ItemHasOrders` both resx, 400-mapping without 404-collision; `b.Amount == CurrentHighestBid` predicate; `Msg_AuctionEnded` reword both languages; `ItemStatus_*` switch with null fallback); E accepted; all 8 date sites + `_ViewImports:2`; pagination 4-tuple/OrderPageSize/numbered-nav/`Orders_PageNavigation`; role-aware cancel redirect; orphan `{0}` clean; pins confirmed; WORKFLOW_STATE drift check clean. Non-blocking observations recorded (see Known issues). Reviewer could not re-run build/tests (no shell in that session) — accepted builder evidence. |
| 2026-12-22 | builder | Sweep implemented (items 1–5 + orphan `{0}` fix + review #2 findings A–D). Package pins: SQLitePCLRaw 2.1.14, Pkcs 9.0.23 design-time-only, Bcl.Cryptography 10.0.16 — `dotnet list package --vulnerable --include-transitive` clean ×4. Order lifecycle: `ConfirmReceiptAsync` (buyer-only, Delivered-only) + POST `/Orders/ConfirmReceipt` + OrderDetail "Завърши поръчката"; `OrderStatus` values pinned. Seller cancel: rejected on **Expired** items (precise auction-win rule; BIN-on-auction stays cancellable — reviewer catch). Dates: 8 sites `.ToLocalTime()` + `CurrentUICulture`, `System.Globalization` in `_ViewImports`; OrderDetail dropped untranslated literal `at` → 24h `HH:mm`. Pagination: service totals + numbered nav (MyItems style) on MyOrders/SellerOrders; Cancel redirect now role-aware (`actorIsSeller`). Review #2: delete guard `Err_ItemHasOrders` (was 500 via Restrict FK after image deletion; API → 400); bid re-entry after being outbid (predicate `b.Amount == CurrentHighestBid`); `Артикулът` typo + `Msg_AuctionEnded` reword; `Err_CannotUpdateStatus` localized status noun. Nit E (TempData `.Value` consistency) accepted, not fixed. resx parity **613/613** (7 new keys). Tests **49/49** (7 new: confirm-receipt ×2, seller-cancel Expired rejected, BIN-on-auction allowed + item restored, pagination totals/slices, delete guard, bid re-entry; bid test uses per-call scopes — stale change-tracker artifact documented in-test). Probes: all routes 200; Privacy "декември 22, 2026"; Me "Член от декември 2026"; bids "22.12.2026 г. 8:40"; OrderDetail "дек 22, 2026 12:00" + confirm button; zero `{0}` leaks. Probe order seeded + cleaned from dev DB. |
| 2026-12-22 | reviewer | Verdict on taxonomy + search round: **BLOCKING: no**. Verified by hand: seeder spec 8/32/95=135, resx 606/606, 41 test cases, `Ok(null)`→204 documented MVC behavior; culture-safe scoring (ToLowerInvariant/Ordinal), DFS cycle guard, no `Html.Raw` on `Path`, XSS-free auto-fill JS, literal `suggest-category` route beats `{id}`, name-resolved test IDs. 6 non-blocking findings — all fixed by builder same round: (1) stale in-flight fetch race → monotonic request seq in Create.cshtml; (2) stale "detected from title" hint after manual change → hidden on widget pointerdown/keydown + trusted `change`; (3) CategorySeeder comment corrected (off-spec categories keep rendering); (4) in-memory `OrderBy(c => c.Name)` → `StringComparer.Ordinal` (×3); (5) `GetCategoryTreeAsync` cycle safety net (trapped nodes surfaced as detached roots) + new regression test `CategoryTree_HandCraftedParentCycle_StillSurfacedByTreeAndFlat`; (6) test count corrected below. After fixes: build 0 errors, tests **42/42**, probe re-run green (autofill applies, hint hides on touch, no JS errors). |
| 2026-12-22 | builder | Search placement + three-tier taxonomy + name-based auto-categorization implemented. Home: exactly 1 `role="search"` (hero, type filter in `<bbb-select>`), header+drawer search suppressed via `isHomePage`; Browse keeps 2. Taxonomy: 135 categories (8 roots/32 subs/95 sub-subs), idempotent upsert seeder on (Name, ParentId), dev items 1–3 & 83–91 keep category IDs; `Category.Keywords` + migration `20261222102930_AddCategoryKeywords` applied to dev DB. `GetAllCategoriesFlatAsync` DFS + `Path`; `SuggestCategoryAsync` (phrase +4/word +3/name-exact +3/prefix +2/depth, threshold 3) at `GET /api/items/suggest-category` (204 on no match). Create page: required `<bbb-select>` with full paths + 450 ms debounced auto-fill, user-touch-wins; resx 606/606 parity. Home highlights from new `GetHomeHighlightsAsync`. Tests **42/42** (11 new; incl. the cycle-safety-net regression test added during review). Headless probes: hero search binds q+type; "Canon EOS Mirrorless Camera" → `Electronics > Cameras & Photo > DSLR & Mirrorless Cameras`; touch-wins holds; hint hides on user touch; no JS errors. Sweep candidates left for next round: OrderDetail date format, seller-cancel-with-bids, unreachable `OrderStatus.Completed`, NU1902/NU1903, MyOrders pagination, forgot-password delivery. |
| 2026-12-22 | builder | Reviewer verdict on dropdown round: BLOCKING yes (required-empty guard dead in Blink — `invalid` fires, `submit` never). Fixed in `0ace263`: `invalid`-event interception + a11y fixes (aria-describedby, arrow-open closed dropdown, disabled options, outside-click focus). Headless probe: empty required select → localized error, focus on trigger, no "not focusable" warning; full create flow → `/Items/Detail/92` (item cleaned up after). Tests 31/31. |
| 2026-12-22 | setup | Two-agent workflow configured (builder + reviewer, mesh installed). Baseline: build clean, 31/31 integration tests passing (AGENTS.md known state, 22.12.2026); 69/69 E2E (docs/STATUS.md, 17.12.2026). |

## Known issues / blockers

- *(none open)*
- Accepted limitation: password recovery by email is not implemented —
  `/Auth/ForgotPassword` is an honest stub pointing to support.
- Accepted nit (review #2 E): `DashboardController` stores `LocalizedString`
  in TempData without `.Value` — renders identically; consistency-only.
- Note (review #2 f): the design-time-only Pkcs pin keeps `runtime` in
  IncludeAssets, so `Pkcs.dll` 9.0.23 lands in app output (additive,
  harmless); the Data pin does **not** flow to Tests (PrivateAssets=all) —
  Tests resolves clean per the vulnerable-package check.
- Future polish candidates (reviewer verdict, non-blocking, recorded
  2026-12-22 — no action this round):
  1. `OrderDetail.cshtml` renders Delivered orders with the same
     "Completed" badge as Completed (no `OrderDetail_Delivered` key;
     `SellerOrders_Delivered` exists) — mildly confusing next to the
     "Complete Order" button.
  2. Pagination nav renders every page number unwindowed — fine at dev
     scale; window it if order counts grow.
  3. Sweep task item 4 cites pre-sweep line numbers (MyOrders:53,
     SellerOrders:66 — now :55/:68). Cosmetic.
- Broad code-quality audit findings (reviewer, 2026-12-22, on `e62afe1` —
  verdict BLOCKING: no; recorded for a polish round, no action this
  round):
  - **MEDIUM — inert Cancel button on checkout page**: `BidByBits/Views/Orders/ConfirmPurchase.cshtml:170-171` — `<bbb-button variant="ghost">` with `asp-controller/asp-action/asp-route-id` but no `href`. BbbButtonTagHelper renders it as `<button type="submit">` outside a form; asp-* attributes stay inert (AnchorTagHelper only processes `<a>`). Clicking does nothing. Fix: add `href="@Url.Action("Detail", "Items", new { id = item.Id })"` (the correct pattern is demonstrated at `Views/Bids/PlaceBid.cshtml:80`).
  - **LOW — inert "Back to Log In" button**: `Views/Auth/ForgotPassword.cshtml:13-15` — bbb-button without href/form renders an inert submit button. Same href fix.
  - **LOW — CSRF logout**: `BidByBits/Controllers/AuthController.cs:83-88` — Logout is the only POST without `[ValidateAntiForgeryToken]`; the layout form injects a token that is never validated. Impact: forced logout only.
  - **LOW — Edit-path validation gap**: `ItemsController.Edit` POST (:163) never checks ModelState and `EditItemViewModel` carries no DataAnnotations, so the manually-built `UpdateItemDto` bypasses its `[Range]`: Description can be cleared on Edit (Create requires it) and the StartPrice upper bound is enforced only on the API path. Service covers title length + StartPrice>0 only.
  - **LOW — auth race**: `AuthService.RegisterAsync/LoginAsync` have no try/catch around SaveChanges; a concurrent same-email registration hits the unique index and surfaces a raw 500 instead of the localized tuple error used everywhere else.
  - **LOW — missing page clamp**: `ItemsController.Browse` and `DashboardController.MyItems` lack the `page < 1` guard that OrdersController (:119/:139) and OrderService (:147/:174) apply; `?page=0` yields a negative Skip.
  - **LOW — unbounded API pageSize**: `ItemsApiController.GetItems` (:36) / `GetUserItems` (:86) pass user-supplied pageSize straight to `Take()` (MVC Browse fixes it at 20); clamp server-side.
  - **CONVENTION — UserProfileController** injects `ApplicationDbContext` directly and keeps profile-update/rating business logic in the controller, unlike every other controller (convention: business logic in BidByBits.Services). Also `Rate()` lets any logged-in user rate any active user with no order-existence requirement (design note).
  - Test-coverage gaps (no action required now): Rate, profile Update/Me/View, BuyNow happy path, MarkShipped/MarkDelivered/Refuse/MarkPaid flows, auction finalizer, MarkSold/CancelItem, language switch, logout, MVC auth flows, PlaceBid happy path are untested; the 49-test baseline covers auth API, items CRUD/search, identity forgery, receipt-confirm, cancel rules, pagination, delete-with-orders, outbid rebid.

## Definition of done (per task)

- `dotnet build BidByBits.sln` → 0 errors.
- `dotnet test BidByBits.sln` → all tests pass (baseline: 49/49 as of 2026-12-22).
- Affected routes verified (`http://localhost:5121`).
- Reviewer returned `BLOCKING: no`.
- This file updated: status `done`, evidence recorded above.