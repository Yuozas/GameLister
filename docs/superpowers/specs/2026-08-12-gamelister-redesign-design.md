# GameLister Redesign — Design

**Date:** 2026-08-12
**Status:** Approved
**Author:** Yuozas + Claude

## Problem

GameLister v2.1 (2022) stores owned games per account, sourced from Steam or entered
manually. It works, but it is uncomfortable to use, and it cannot currently be built from a
clone. This redesign fixes the discomfort at its source, adds Epic Games accounts, and
moves the project to modern .NET.

### Root causes found by reading every tracked source file

The discomfort is not vague "console-ness". It has specific, identified causes:

1. **Success is reported as an error.** `JsonFileGameListHandler` sets
   `badResponse = string.Empty` on success (lines 65, 112, 150, 176) — never `null`. All
   six call sites test `if (badResponse is not null)`, which is *always* true
   (`SteamFetchGamesCommand.cs:58`, `SaveGameCommand.cs:35`, `DeleteGameCommand.cs:35`,
   `DeleteAccountCommand.cs:30`, `SaveAccountCommand.cs:31`,
   `SaveSteamAccountCommand.cs:28`). Every successful operation therefore calls
   `RespondBad("")` → `Console.Clear()` (`CommandHandler.cs:24-28`). During `fetch games`,
   `SaveGame` runs once per game, so a refresh of the real 236-game library clears the
   console **236 times**.
2. **`async void` fetch.** `SteamFetchGamesCommand.Run()` is `async void`
   (`SteamFetchGamesCommand.cs:33`). The command loop (`ProgramHandler.cs:37-39`) proceeds
   at the first `await`, so the prompt reprints while HTTP is in flight and results land on
   top of typing. No progress indication.
3. **236 full file rewrites per fetch.** Each `SaveGame` performs a complete read →
   deserialize → serialize → write of the whole library (`JsonFileGameListHandler.cs:66,
   107`).
4. **Blanket `catch {}` in every command.** A private profile, bad key, or rate limit all
   collapse to `"Failed to fetch games, unhandled exception..."`. Root cause is never
   observable.
5. **CWD-relative paths.** `GameListData.FILE_LOCATION` is a bare filename, resolved
   against the working directory. Launching via a shortcut, or from any other directory,
   silently creates a *new empty library* instead of finding the existing one.
6. **Two silos.** Manual and Steam use separate files and separate command sets. `list` and
   `find` only see the currently switched-in lister, so no query can span platforms. Adding
   Epic as a third silo would compound this.
7. **Command discovery.** The first screen accepts only the literal phrase
   `start command lister`. No abbreviations, numbers, completion, or fuzzy matching — in an
   app whose headline feature is fuzzy matching. A typo clears the screen and dumps full
   help. `ProgramHandler.GetCommandsHandler()` also rebuilds the handler and re-runs
   `CreateFileIfDoesntExist()` on every loop iteration.

### Additional correctness bugs

| Location | Defect |
|---|---|
| `ConsoleWritter.cs:10` / `ConsoleReader.cs:10` | Swapped: the *writer* sets `Console.InputEncoding`, the *reader* sets `Console.OutputEncoding`. Masked because `Main.cs` passes Unicode to both. |
| `ConsoleReader.cs:21` | `ReadLineDeclineEmpty` tests `line is null`. `Console.ReadLine()` returns `""` on Enter and `null` only at EOF, so empty input is accepted and later surfaces as the misleading "Invalid file." |
| `Levenshtein.cs:35-36` | `ComputeLevenshteinDistance` returns **1** for identical strings instead of 0. Masked inside `CalculateSimilarity` by an earlier early-return; wrong for any direct caller. |
| `JsonFileGameListHandler.cs:204-205` | `GameExists` calls `.Games.Any()` on a `FirstOrDefault` result with no null guard. |
| `SteamFetchGamesCommand.cs:48` | `long.Parse(account.Id ?? "")` throws on non-numeric id, swallowed by the blanket catch. |
| `AsyncRequestService.cs:5`, `PlayerService.cs:31` | A new `HttpClient` per request (new service instance per call). No timeout, no retry. `GetStreamAsync` discards Steam's error body. |
| `FindSimilarGames` + `GetSortedInfo` | Both `OrderBy(Similarity)` **ascending** — worst matches first — with no result cap. All 236 rows print, best match scrolled off the bottom. |
| `JsonFileGameListHandler.SaveFile` | `File.Create` truncates before serializing; a crash mid-write destroys the library. |
| Storage | Steam API key in plaintext `apiKey.topSecret`. |
| Build | `.gitignore` excludes `GameLister.sln` and both `.csproj` files — the repo does not build from a clone. `Executable/GameLister.exe` (59 MB) is committed instead; `.git` is ~27 MB, almost entirely binaries. |
| Dependencies | Two JSON stacks (Newtonsoft in GameLister, System.Text.Json in the API client). `Microsoft.AspNetCore.WebUtilities` pulled in solely for `QueryHelpers.AddQueryString`. |
| Naming | `ConsoleWritter.cs` vs class `ConsoleWriter`; `ICommandsHoler.cs`; `SaveSecrectsCommands`; `GameOwner.cs` contains `GamesOwner`; `FullGameListCommandsHolder` declares `namespace GameLister.Data` while living in `Models/CommandsHolders`. |
| Tests | None. |

## Decisions

| Decision | Choice | Rationale |
|---|---|---|
| Medium | Rich TUI (Spectre.Console) | Keeps the single double-click exe; attacks discoverability directly; far less work than a GUI for an app that is fundamentally list-and-search. |
| Epic data source | Unofficial launcher OAuth (Legendary-style) | The only route to a real, complete, automatically-refreshed owned list. Accepted knowingly: undocumented, unsupported, arguably against Epic ToS, and it breaks when Epic changes endpoints. |
| Target framework | `net10.0` | Current LTS, supported to Nov 2028. SDK 10.0.400 confirmed installed. |
| Storage location | Portable, **exe-relative** (`AppContext.BaseDirectory`) | Preserves the movable-folder property. Exe-relative rather than CWD-relative fixes root cause 5. |
| Secrets | DPAPI (`CurrentUser`) | An Epic refresh token grants account access; plaintext on disk is not acceptable for it. No password prompt, no extra dependency. |
| Scope | New core, port the good parts | Refactoring in place preserves `out string badResponse` and the per-lister silo — the two structures that cause the worst symptoms. |
| Git history | Purge committed exes with `git-filter-repo` | Approved by Yuozas. Force-push to a public repo; no known forks or collaborators. |

## Architecture

```
GameLister.sln
├── src/
│   ├── GameLister.Core/          domain, storage, search — BCL only, no HTTP, no UI
│   ├── GameLister.Sources.Steam/ Steam Web API client
│   ├── GameLister.Sources.Epic/  Epic OAuth + library service (quarantined)
│   └── GameLister.App/           Spectre.Console TUI + composition root
└── tests/
    └── GameLister.Tests/         xUnit
```

All projects target `net10.0` with `<Nullable>enable</Nullable>`,
`<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, and
`<AnalysisLevel>latest-recommended</AnalysisLevel>`.

Epic is a separate assembly deliberately: it is the component expected to break when Epic
changes its endpoints, and that failure must not be able to reach storage or search.

`GameLister.Core` references only the BCL, so the domain is testable without a network.

**Dependencies:** `Spectre.Console` (App), `System.Security.Cryptography.ProtectedData`
(Core). Newtonsoft.Json and `Microsoft.AspNetCore.WebUtilities` are both dropped —
System.Text.Json throughout, and query-string building is a few lines of `string.Join`
rather than an ASP.NET dependency.

## Data model

```csharp
public enum Platform { Manual, Steam, Epic }

public sealed record Game(string Name, string? PlatformId = null);

public sealed record Account(Platform Platform, string Id, string Name);

public sealed record AccountLibrary(Account Account, IReadOnlyList<Game> Games);

public sealed class Library
{
    public int SchemaVersion { get; init; } = 1;
    public IReadOnlyList<AccountLibrary> Accounts { get; init; } = [];
}
```

Account identity is `(Platform, Id)`, so a Steam and an Epic account may share a display
name without colliding — the current name-only keying cannot express this. `PlatformId` on
`Game` holds the Steam appid or Epic catalogItemId, making dedup reliable rather than
title-string-based.

One store is what makes Epic cheap: search walks a single `Library` and reports platform
per hit, so one query spans Steam, Epic and manual. There is no lister to switch into, and
`GameListerHolder`, `GameListHolderHolder`, `CommandsHolder` and
`CommandsHandlerSwitchCommandsCommand` are all deleted.

### Storage

Files resolve from `AppContext.BaseDirectory`:

- `library.json` — System.Text.Json, indented, human-readable.
- `secrets.dat` — DPAPI-protected; holds the Steam API key and Epic access/refresh tokens.

Writes are atomic: serialize to `library.json.tmp`, then
`File.Move(tmp, dest, overwrite: true)`. A crash mid-save can no longer truncate the
library. Fetch performs **one** write at the end rather than one per game — 236 rewrites
become 1.

### Migration

On first run, when `library.json` is absent, the app looks for legacy files **next to the
exe**:

- `SteamGamesOwned.hahaha69joke` → Steam accounts, ids preserved.
- `GamesOwned.haha69joke` → Manual accounts (currently `[]`).
- `apiKey.topSecret` → encrypted into `secrets.dat`.

**The new build will not live in the old folder.** The existing v2.1 data sits in
`E:\Desktop\GameLister v2.1\` (5 accounts, 236 games, last written 2026-04-20), so an
exe-relative-only search would find nothing and silently start empty — the same class of
failure as root cause 5. Migration therefore also offers an explicit **"Import from
previous version"** action in the TUI that accepts a folder path, usable at any time rather
than only on first run.

Legacy files are renamed `*.migrated` (in place, in whichever folder they were read from),
never deleted, so a mis-mapping is recoverable. Import is idempotent: re-importing the same
folder merges by `(Platform, Id)` and adds no duplicates.

Migration is verified against the real 7 KB data file as a test case, not only a synthetic
happy path.

## Game sources

```csharp
public interface IGameSource
{
    Platform Platform { get; }
    Task<IReadOnlyList<Game>> FetchOwnedGamesAsync(
        Account account, IProgress<string> progress, CancellationToken ct);
}
```

### Steam

A tidy-up of the existing client: one injected `HttpClient` rather than one per request, an
explicit timeout, and non-2xx responses read the body so Steam's own error message reaches
the user. Steam id validation moves to account creation, so a malformed id is rejected when
typed instead of throwing mid-fetch. A private profile currently yields an empty list with
no signal; it becomes an explicit warning.

### Epic

Two stages:

1. **Auth.** The app opens Epic's login page in the browser. After signing in, the user
   copies the `authorizationCode` from the resulting JSON page and pastes it back. The app
   exchanges it for access and refresh tokens against Epic's oauth endpoint using the
   public launcher client credentials, storing both in `secrets.dat`. Subsequent runs
   refresh silently; when the refresh token expires (historically a few weeks), the user
   gets a plain "Epic login expired, re-authenticate?" prompt rather than a crash.
2. **Library.** The library endpoint returns *entitlements* — catalog item ids and
   namespaces, cursor-paginated — **not display names**. Names require a second bulk call
   to Epic's catalog service. The entitlement list also contains non-games (Unreal Engine
   assets, plugins, DLC), so results are filtered to games by catalog category.

**Confidence note.** The shape of this flow is well established (it is what the
open-source Legendary client does, and the endpoints are public knowledge), but Epic's
current live response format is **unverified** and cannot be verified without running it
against a real account. The first implementation therefore logs raw responses behind a
`--diagnose` flag, and the first successful fetch is treated as the proof. Every other
claim in this design is verifiable by compiling and testing; this one is empirical.

## Presentation

`Console.Clear()` is removed as a control-flow device. Spectre owns the screen and results
persist while working.

- **Main menu** — arrow-key navigation; no command phrases to memorize.
- **Search** — a single box spanning every account and platform. Exact and substring
  matches rank above fuzzy ones; Levenshtein is the fallback, not the whole ranking.
- **Results** — a table with a Platform column, **best match first**, capped at 20 rows with
  an "…and N more" indicator.
- **Fetch** — all accounts concurrently, one progress line each, genuinely awaited, Esc to
  cancel. Ends in a summary table of added / unchanged / failed per account. A single
  account's failure no longer aborts the run.
- **Accounts** — add, remove, and re-authenticate Epic from one screen.

## Error handling

`out string badResponse` is removed entirely. That convention *is* root cause 1: it gave
success and failure a shared representation, which is why all six call sites got it wrong
identically.

The split between the two mechanisms is explicit, so it is not decided per-call-site:

- **Expected, user-correctable outcomes return `Result`** — "account already exists", "no
  such game", "profile is private". These are values the caller must handle.
- **Unexpected failures throw typed exceptions** — `SteamApiException`, `EpicAuthException`,
  `LibraryStorageException`. These are not routine control flow.

The TUI catches at exactly one place — the command boundary — displaying the message, with
the full exception and stack trace behind the `--verbose` command-line flag.

Two fixes are structural rather than disciplinary, per "rules belong in compilers":

- A `Result` type makes the success-as-error bug **unwritable**, not merely detectable.
- The command interface returns `Task`, so `async void` cannot be written at all.

`<Nullable>enable</Nullable>` with warnings-as-errors would independently have caught the
unguarded `FirstOrDefault().Games.Any()` NRE.

## Testing

xUnit. Targeted at the defects that actually occurred, not at a coverage number:

- **Migration against the real 7 KB data file** — 5 accounts, 236 games, ids intact. The
  highest-value test in the suite.
- `Levenshtein.ComputeLevenshteinDistance` returning 1 instead of 0 for identical strings.
- Search ranking: best match first; exact beats substring beats fuzzy.
- Atomic write: a simulated crash mid-save leaves the previous library intact.
- Both sources against recorded JSON fixtures, including a private Steam profile and an
  Epic library page containing non-game entitlements.

## Repository

- `.gitignore` replaced with standard `dotnet new gitignore` output; `GameLister.sln` and
  all `.csproj` files committed. A clone becomes `git clone && dotnet build`, which it has
  never been.
- `Executable/` deleted. Tagging produces a self-contained single-file build attached to a
  GitHub Release.
- GitHub Actions builds and tests on push.
- README rewritten with build instructions, the Steam API key step, and an explicit note
  that Epic uses the unofficial launcher flow and may break.
- **History purge (last step, after all other work is pushed).** `git-filter-repo` strips
  both committed exe blobs from all 36 commits, followed by a force-push. Prerequisites to
  verify at the time: the working clone is currently `--depth=50` and filter-repo refuses
  shallow repositories, so it must be unshallowed first; `git-filter-repo` may need
  installing. A backup branch is pushed before the force-push so the operation stays
  recoverable until that moment.

## Delivery order

The work is one coherent project but not one commit. Each phase leaves the repository in a
working, verifiable state, so it can be parked between phases without leaving a wound.

1. **Buildable skeleton.** Solution, projects, `.gitignore` fix, CI. Ends with a green
   `dotnet build` and `dotnet test` from a fresh clone — something the repo cannot do today.
2. **Core + migration.** Domain, atomic storage, search ranking, import of the real v2.1
   data. Ends with the 236 games proven to survive the round trip.
3. **TUI.** Spectre menus, search, accounts. Ends with a usable app on the migrated data,
   with no fetching yet.
4. **Steam source.** Port and fix the existing client. Ends with a real refresh against the
   5 live accounts.
5. **Epic source.** OAuth, library paging, catalog name resolution, filtering. Ends with a
   real Epic account fetched — the empirical proof called out above.
6. **Release + history purge.** Self-contained build, GitHub Release, README, then
   `git-filter-repo` and the force-push, last.

Epic deliberately comes after Steam: phase 4 exercises the whole `IGameSource` path against
an API that is documented and stable, so when phase 5 misbehaves the fault is isolated to
Epic rather than to the abstraction.

## Out of scope

- Playtime tracking. Steam returns `playtime_forever` and the model is one field from
  supporting it, but it is not a current requirement.
- GOG, Ubisoft Connect, Battle.net. `IGameSource` accommodates them; none are being built.
- Bulk actions from the old `Todo.md`. The TUI's multi-line paste input for manual games
  covers the original motivating example; anything further is deferred.
- Cross-machine sync. DPAPI deliberately ties secrets to this Windows user.
