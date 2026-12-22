# BidByBits — working agreement

Bulgarian auction/classifieds marketplace. .NET 10 / ASP.NET Core MVC / Razor
views / Bootstrap 5 / EF Core + SQLite (dev) / xUnit. UI is localized
(Bulgarian default, English secondary).

Solution `BidByBits.sln`, four projects:
`BidByBits` (controllers, views, middleware, `Program.cs`),
`BidByBits.Data` (DbContext, models, DTOs, migrations, `.resx`),
`BidByBits.Services` (Auth, Items, Bids, Orders, Seeding),
`BidByBits.Tests` (`BidByBitsIntegrationTests.cs`, SQLite test host).

## Two-agent workflow (builder + reviewer)

Work on a task is done by two agents on two different Qwen4 servers:

- **builder** — primary agent, model `local/qwen3-coder` (Qwen4 35B @ :9931).
  The only code writer. Defined in `.opencode/agents/builder.md`.
- **reviewer** — model `local-abliterated/qwen4-35b-a3b-abliterated-ud`
  (Qwen4 35B Abliterated @ :9932), edit+shell denied. Runs as a background
  subagent of builder, or as a primary agent in a second terminal. Defined
  in `.opencode/agents/reviewer.md`.

Rules:

1. `WORKFLOW_STATE.md` (repo root) is the shared source of truth: task,
   acceptance criteria, file ownership, status log. **Read it first, update
   it after every milestone.** It supersedes the "Known state" snapshot
   below.
2. File ownership: builder writes source; reviewer writes only the status
   section of `WORKFLOW_STATE.md`. Never edit a file another agent claims
   there — message the owner instead.
3. Standard loop: launch `/workflow <task>` (or delegate manually) →
   reviewer maps affected files and edge cases → builder implements and
   verifies → reviewer re-checks the diff → repeat until `BLOCKING: no`.
4. Two-terminal mode (mesh): open a second terminal in this repo, switch its
   agent to `reviewer` (Tab), and peers exchange milestones via
   `mesh_peers` / `mesh_send` (opencode-mesh plugin). Etiquette: run
   `mesh_peers` before every send, target exact session IDs, send body text
   only (the system adds the sender header), and treat `via: "queued"` as
   "delivered later" — confirm completion by reply, not by receipt.
5. Both agents generating in parallel is safe because they run on different
   model servers; do not point both at :9931 for long tasks (single-slot
   queueing).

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

## Known state

The authoritative, current test baseline lives in `WORKFLOW_STATE.md`
("Status log" + "Known issues"). Do not trust dated snapshots in this file;
read the state file before assuming a test is "known failing".
