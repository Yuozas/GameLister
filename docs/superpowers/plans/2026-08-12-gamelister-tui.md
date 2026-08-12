# GameLister TUI Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A runnable GameLister that opens on a menu, searches all 236 migrated games across platforms, manages accounts, and imports a v2.1 folder â€” with no memorized command phrases and no `Console.Clear()` as control flow.

**Architecture:** A `GameLister.App` console project on top of the existing `GameLister.Core`. All mutable state lives in one testable `LibrarySession` that owns the `Library` and its store; screens are thin and stateless, taking the session and an `IAnsiConsole`. Spectre.Console owns rendering, so screens are testable with `Spectre.Console.Testing`.

**Tech Stack:** .NET 10, Spectre.Console, Spectre.Console.Testing, xUnit.

**Spec:** `docs/superpowers/specs/2026-08-12-gamelister-redesign-design.md` (phase 3)
**Depends on:** `docs/superpowers/plans/2026-08-12-gamelister-foundation.md` (complete, 60 tests green)

## Global Constraints

- All constraints from the foundation plan still apply: `net10.0`, nullable enabled, `TreatWarningsAsErrors`, no `out string badResponse`, no `async void`, exe-relative paths.
- `Console.Clear()` is **never** used as control flow. Spectre owns the screen.
- Screens never touch the filesystem directly â€” they go through `LibrarySession`.
- Every command handler returns `Task`, never `void`.
- Exceptions are caught at exactly one place (`AppShell`), which renders the message; `--verbose` adds the stack trace.
- Fetching is **out of scope** â€” Steam is phase 4, Epic phase 5. The Accounts screen shows a clearly-labelled "not available until the Steam source lands" notice rather than a dead menu entry.
- No real account names or SteamID64 values in committed tests or fixtures.

---

## File Structure

| Path | Responsibility |
|---|---|
| `src/GameLister.App/GameLister.App.csproj` | Console project, Spectre.Console reference |
| `src/GameLister.App/Program.cs` | Composition root; parses `--verbose`, wires stores, starts shell |
| `src/GameLister.App/AppOptions.cs` | Parsed command-line flags |
| `src/GameLister.App/LibrarySession.cs` | Owns the `Library` + `ILibraryStore`; the only mutable state |
| `src/GameLister.App/AppShell.cs` | Main menu loop and the single exception boundary |
| `src/GameLister.App/Screens/IScreen.cs` | Screen contract |
| `src/GameLister.App/Screens/SearchScreen.cs` | Query prompt + ranked results table |
| `src/GameLister.App/Screens/AccountsScreen.cs` | List, add manual, remove |
| `src/GameLister.App/Screens/ImportScreen.cs` | Import a v2.1 folder |
| `src/GameLister.App/Rendering/HitTable.cs` | Renders `IReadOnlyList<SearchHit>` to a Spectre table |
| `src/GameLister.App/Rendering/AccountTable.cs` | Renders accounts with per-platform counts |
| `tests/GameLister.Tests/App/**` | Tests for session and rendering |

---

### Task 1: App project that runs and shows a menu

**Files:**
- Create: `src/GameLister.App/GameLister.App.csproj`
- Create: `src/GameLister.App/AppOptions.cs`
- Create: `src/GameLister.App/Program.cs`
- Test: `tests/GameLister.Tests/App/AppOptionsTests.cs`

**Interfaces:**
- Consumes: nothing yet.
- Produces: `AppOptions` with `bool Verbose` and `static AppOptions Parse(string[] args)`. A runnable `dotnet run --project src/GameLister.App`.

- [ ] **Step 1: Create the project**

```bash
dotnet new console -o src/GameLister.App -n GameLister.App
dotnet sln add src/GameLister.App/GameLister.App.csproj
dotnet add src/GameLister.App/GameLister.App.csproj reference src/GameLister.Core/GameLister.Core.csproj
dotnet add src/GameLister.App/GameLister.App.csproj package Spectre.Console
dotnet add tests/GameLister.Tests/GameLister.Tests.csproj package Spectre.Console.Testing
dotnet add tests/GameLister.Tests/GameLister.Tests.csproj reference src/GameLister.App/GameLister.App.csproj
```

Strip `TargetFramework`, `Nullable` and `ImplicitUsings` from the generated csproj â€” `Directory.Build.props` supplies them.

- [ ] **Step 2: Write the failing test**

```csharp
using GameLister.App;

namespace GameLister.Tests.App;

public class AppOptionsTests
{
    [Fact]
    public void Parse_NoArgs_VerboseOff()
        => Assert.False(AppOptions.Parse([]).Verbose);

    [Fact]
    public void Parse_VerboseFlag_VerboseOn()
        => Assert.True(AppOptions.Parse(["--verbose"]).Verbose);

    [Fact]
    public void Parse_ShortVerboseFlag_VerboseOn()
        => Assert.True(AppOptions.Parse(["-v"]).Verbose);

    [Fact]
    public void Parse_IsCaseInsensitive()
        => Assert.True(AppOptions.Parse(["--VERBOSE"]).Verbose);

    [Fact]
    public void Parse_UnknownArgs_AreIgnored()
        => Assert.False(AppOptions.Parse(["--wat", "nonsense"]).Verbose);
}
```

- [ ] **Step 3: Run to verify it fails**

Run: `dotnet test --filter FullyQualifiedName~AppOptionsTests`
Expected: FAIL â€” `AppOptions` does not exist.

- [ ] **Step 4: Implement `AppOptions`**

```csharp
namespace GameLister.App;

/// <param name="Verbose">When set, the exception boundary prints full stack traces.</param>
public sealed record AppOptions(bool Verbose)
{
    public static AppOptions Parse(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        var verbose = args.Any(a =>
            string.Equals(a, "--verbose", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(a, "-v", StringComparison.OrdinalIgnoreCase));

        return new AppOptions(verbose);
    }
}
```

- [ ] **Step 5: Write a placeholder `Program.cs` that runs**

```csharp
using GameLister.App;
using Spectre.Console;

var options = AppOptions.Parse(args);

AnsiConsole.Write(new FigletText("GameLister").Color(Color.SteelBlue));
AnsiConsole.MarkupLine($"[grey]verbose: {options.Verbose}[/]");

return 0;
```

This is replaced in Task 4; it exists so the project is provably runnable now.

- [ ] **Step 6: Run tests and the app**

Run: `dotnet test --filter FullyQualifiedName~AppOptionsTests` â†’ PASS (5 tests)
Run: `dotnet run --project src/GameLister.App` â†’ prints the banner and exits 0.

- [ ] **Step 7: Commit**

```bash
git add src/GameLister.App tests/GameLister.Tests
git commit -m "feat: add GameLister.App console project with Spectre"
```

---

### Task 2: LibrarySession

The only mutable state in the app. Screens mutate through it and never touch a store, so persistence is tested once here rather than in every screen.

**Files:**
- Create: `src/GameLister.App/LibrarySession.cs`
- Test: `tests/GameLister.Tests/App/LibrarySessionTests.cs`

**Interfaces:**
- Consumes: `Library`, `Account`, `Game`, `Platform`, `Result`, `ILibraryStore`, `SearchHit`, `GameSearch`.
- Produces: `LibrarySession(ILibraryStore store)` with `Library Current`, `void Reload()`, `Result AddManualAccount(string name)`, `Result RemoveAccount(Platform, string id)`, `Result ReplaceGames(Platform, string id, IReadOnlyList<Game>)`, `Result ImportFrom(string folder)`, `IReadOnlyList<SearchHit> Search(string query, int limit)`, and `int TotalGames`. Every mutating method persists on success.

- [ ] **Step 1: Write the failing tests**

```csharp
using GameLister.App;
using GameLister.Core.Model;
using GameLister.Core.Storage;

namespace GameLister.Tests.App;

public sealed class LibrarySessionTests : IDisposable
{
    private readonly string _directory =
        Directory.CreateTempSubdirectory("gamelister-session").FullName;

    private string LibraryPath => Path.Combine(_directory, "library.json");

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private LibrarySession NewSession() => new(new JsonLibraryStore(LibraryPath));

    [Fact]
    public void AddManualAccount_PersistsImmediately()
    {
        var session = NewSession();
        Assert.True(session.AddManualAccount("boxed copies").IsSuccess);

        // A brand new session reading the same file must see it.
        Assert.NotNull(NewSession().Current.Find(Platform.Manual, "boxed copies"));
    }

    [Fact]
    public void AddManualAccount_RejectsDuplicate()
    {
        var session = NewSession();
        session.AddManualAccount("dupe");

        var result = session.AddManualAccount("dupe");

        Assert.False(result.IsSuccess);
        Assert.Contains("already exists", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void AddManualAccount_RejectsBlankName()
    {
        var result = NewSession().AddManualAccount("   ");
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void RemoveAccount_PersistsImmediately()
    {
        var session = NewSession();
        session.AddManualAccount("gone");

        Assert.True(session.RemoveAccount(Platform.Manual, "gone").IsSuccess);
        Assert.Empty(NewSession().Current.Accounts);
    }

    [Fact]
    public void RemoveAccount_UnknownAccountFails()
        => Assert.False(NewSession().RemoveAccount(Platform.Steam, "nope").IsSuccess);

    [Fact]
    public void ReplaceGames_PersistsImmediately()
    {
        var session = NewSession();
        session.AddManualAccount("shelf");

        var result = session.ReplaceGames(
            Platform.Manual, "shelf", [new Game("Heroes of Might and Magic III")]);

        Assert.True(result.IsSuccess);
        Assert.Single(NewSession().Current.Find(Platform.Manual, "shelf")!.Games);
    }

    [Fact]
    public void TotalGames_CountsAcrossAccounts()
    {
        var session = NewSession();
        session.AddManualAccount("a");
        session.AddManualAccount("b");
        session.ReplaceGames(Platform.Manual, "a", [new Game("One"), new Game("Two")]);
        session.ReplaceGames(Platform.Manual, "b", [new Game("Three")]);

        Assert.Equal(3, session.TotalGames);
    }

    [Fact]
    public void Search_UsesCurrentLibrary()
    {
        var session = NewSession();
        session.AddManualAccount("a");
        session.ReplaceGames(Platform.Manual, "a", [new Game("Elden Ring")]);

        var hits = session.Search("elden", 20);

        Assert.Single(hits);
        Assert.Equal("Elden Ring", hits[0].Game.Name);
    }

    [Fact]
    public void ImportFrom_MissingFolder_Fails()
        => Assert.False(NewSession().ImportFrom(Path.Combine(_directory, "nope")).IsSuccess);
}
```

- [ ] **Step 2: Run to verify it fails**

Run: `dotnet test --filter FullyQualifiedName~LibrarySessionTests`
Expected: FAIL â€” `LibrarySession` does not exist.

- [ ] **Step 3: Implement**

```csharp
using GameLister.Core.Migration;
using GameLister.Core.Model;
using GameLister.Core.Results;
using GameLister.Core.Search;
using GameLister.Core.Storage;

namespace GameLister.App;

/// <summary>
/// Owns the in-memory library and persists every successful mutation.
/// </summary>
/// <remarks>
/// Screens mutate through this and never touch a store, so "did it save?" is answered
/// in one place. v2.1 rebuilt its command handler and re-ran file creation on every
/// single loop iteration; the library is loaded once here and kept.
/// </remarks>
public sealed class LibrarySession
{
    private readonly ILibraryStore _store;

    public LibrarySession(ILibraryStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        Current = store.Load();
    }

    public Library Current { get; private set; }

    public int TotalGames => Current.Accounts.Sum(a => a.Games.Count);

    public void Reload() => Current = _store.Load();

    public Result AddManualAccount(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return Result.Failure("Account name must not be empty.");

        var trimmed = name.Trim();

        // Manual accounts have no external id, so the name is the id.
        return Commit(Current.WithAccount(new Account(Platform.Manual, trimmed, trimmed)));
    }

    public Result RemoveAccount(Platform platform, string id)
        => Commit(Current.WithoutAccount(platform, id));

    public Result ReplaceGames(Platform platform, string id, IReadOnlyList<Game> games)
        => Commit(Current.WithGames(platform, id, games));

    public Result ImportFrom(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
            return Result.Failure("Folder path must not be empty.");

        var outcome = LegacyImporter.ImportFrom(folder.Trim().Trim('"'), Current);
        if (!outcome.IsSuccess) return Result.Failure(outcome.Error!);

        Current = outcome.Value.Library;
        _store.Save(Current);
        return Result.Success();
    }

    public LegacyImportOutcome? LastImport { get; private set; }

    public IReadOnlyList<SearchHit> Search(string query, int limit)
        => GameSearch.Search(Current, query, limit);

    private Result Commit(Result<Library> change)
    {
        if (!change.IsSuccess) return Result.Failure(change.Error!);

        Current = change.Value;
        _store.Save(Current);
        return Result.Success();
    }
}
```

- [ ] **Step 4: Run to verify they pass**

Run: `dotnet test --filter FullyQualifiedName~LibrarySessionTests`
Expected: PASS (9 tests).

- [ ] **Step 5: Commit**

```bash
git add src/GameLister.App/LibrarySession.cs tests/GameLister.Tests/App/LibrarySessionTests.cs
git commit -m "feat: add LibrarySession owning library state and persistence"
```

---

### Task 3: Result rendering

**Files:**
- Create: `src/GameLister.App/Rendering/HitTable.cs`
- Create: `src/GameLister.App/Rendering/AccountTable.cs`
- Test: `tests/GameLister.Tests/App/HitTableTests.cs`

**Interfaces:**
- Consumes: `SearchHit`, `Library`, `MatchKind`.
- Produces: `HitTable.Render(IAnsiConsole console, IReadOnlyList<SearchHit> hits, int totalMatches, int totalGames)` and `AccountTable.Render(IAnsiConsole console, Library library)`.

- [ ] **Step 1: Write the failing tests**

Spectre's `TestConsole` captures output as text, so rendering is assertable.

```csharp
using GameLister.App.Rendering;
using GameLister.Core.Model;
using GameLister.Core.Search;
using Spectre.Console.Testing;

namespace GameLister.Tests.App;

public class HitTableTests
{
    private static SearchHit Hit(string game, Platform platform, string account, MatchKind kind)
        => new(new Game(game), new Account(platform, "id", account), kind, 1.0);

    [Fact]
    public void Render_ShowsGamePlatformAndAccount()
    {
        var console = new TestConsole();

        HitTable.Render(console, [Hit("Elden Ring", Platform.Steam, "main_account", MatchKind.Exact)], 1, 236);

        Assert.Contains("Elden Ring", console.Output, StringComparison.Ordinal);
        Assert.Contains("Steam", console.Output, StringComparison.Ordinal);
        Assert.Contains("main_account", console.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_NoHits_ShowsNothingFoundMessage()
    {
        var console = new TestConsole();

        HitTable.Render(console, [], 0, 236);

        Assert.Contains("No games matched", console.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_TruncatedResults_ReportsHowManyMore()
    {
        var console = new TestConsole();
        var hits = Enumerable.Range(0, 20)
            .Select(i => Hit($"Game {i}", Platform.Steam, "acct", MatchKind.Contains))
            .ToArray();

        HitTable.Render(console, hits, totalMatches: 34, totalGames: 236);

        Assert.Contains("14 more", console.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_NotTruncated_DoesNotReportMore()
    {
        var console = new TestConsole();

        HitTable.Render(console, [Hit("Elden Ring", Platform.Steam, "a", MatchKind.Exact)], 1, 236);

        Assert.DoesNotContain("more", console.Output, StringComparison.OrdinalIgnoreCase);
    }
}
```

- [ ] **Step 2: Run to verify it fails**

Run: `dotnet test --filter FullyQualifiedName~HitTableTests`
Expected: FAIL â€” `HitTable` does not exist.

- [ ] **Step 3: Implement `HitTable`**

```csharp
using GameLister.Core.Search;
using Spectre.Console;

namespace GameLister.App.Rendering;

public static class HitTable
{
    public static void Render(
        IAnsiConsole console,
        IReadOnlyList<SearchHit> hits,
        int totalMatches,
        int totalGames)
    {
        ArgumentNullException.ThrowIfNull(console);
        ArgumentNullException.ThrowIfNull(hits);

        if (hits.Count == 0)
        {
            console.MarkupLine($"[yellow]No games matched.[/] [grey]({totalGames} in library)[/]");
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderColor(Color.Grey)
            .AddColumn("Game")
            .AddColumn("Platform")
            .AddColumn("Account")
            .AddColumn("Match");

        foreach (var hit in hits)
        {
            table.AddRow(
                Markup.Escape(hit.Game.Name),
                $"[{PlatformColour(hit.Account.Platform)}]{hit.Account.Platform}[/]",
                Markup.Escape(hit.Account.Name),
                $"[grey]{Describe(hit)}[/]");
        }

        console.Write(table);

        var hidden = totalMatches - hits.Count;
        if (hidden > 0)
            console.MarkupLine($"[grey]...and {hidden} more of {totalMatches} matches.[/]");
    }

    private static string Describe(SearchHit hit) => hit.Kind switch
    {
        MatchKind.Exact => "exact",
        MatchKind.StartsWith => "prefix",
        MatchKind.Contains => "contains",
        MatchKind.AllWords => "all words",
        _ => $"~{hit.Similarity:P0}",
    };

    private static string PlatformColour(Core.Model.Platform platform) => platform switch
    {
        Core.Model.Platform.Steam => "blue",
        Core.Model.Platform.Epic => "magenta",
        _ => "grey",
    };
}
```

- [ ] **Step 4: Implement `AccountTable`**

```csharp
using GameLister.Core.Model;
using Spectre.Console;

namespace GameLister.App.Rendering;

public static class AccountTable
{
    public static void Render(IAnsiConsole console, Library library)
    {
        ArgumentNullException.ThrowIfNull(console);
        ArgumentNullException.ThrowIfNull(library);

        if (library.Accounts.Count == 0)
        {
            console.MarkupLine("[yellow]No accounts yet.[/]");
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderColor(Color.Grey)
            .AddColumn("Account")
            .AddColumn("Platform")
            .AddColumn(new TableColumn("Games").RightAligned());

        foreach (var account in library.Accounts.OrderBy(a => a.Account.Platform)
                                                .ThenBy(a => a.Account.Name, StringComparer.OrdinalIgnoreCase))
        {
            table.AddRow(
                Markup.Escape(account.Account.Name),
                account.Account.Platform.ToString(),
                account.Games.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        console.Write(table);
    }
}
```

- [ ] **Step 5: Run to verify they pass**

Run: `dotnet test --filter FullyQualifiedName~HitTableTests`
Expected: PASS (4 tests).

- [ ] **Step 6: Commit**

```bash
git add src/GameLister.App/Rendering tests/GameLister.Tests/App/HitTableTests.cs
git commit -m "feat: add search result and account table rendering"
```

---

### Task 4: Shell and screens

This is the task that makes the app usable. Rendering and state are already tested; these are the interactive shells around them.

**Files:**
- Create: `src/GameLister.App/Screens/SearchScreen.cs`
- Create: `src/GameLister.App/Screens/AccountsScreen.cs`
- Create: `src/GameLister.App/Screens/ImportScreen.cs`
- Create: `src/GameLister.App/AppShell.cs`
- Modify: `src/GameLister.App/Program.cs` (replace the placeholder)

**Interfaces:**
- Consumes: `LibrarySession`, `HitTable`, `AccountTable`, `AppOptions`.
- Produces: `AppShell(IAnsiConsole console, LibrarySession session, AppOptions options)` with `Task RunAsync()`.

- [ ] **Step 1: Implement `SearchScreen`**

```csharp
using GameLister.App.Rendering;
using GameLister.Core.Search;
using Spectre.Console;

namespace GameLister.App.Screens;

public sealed class SearchScreen(IAnsiConsole console, LibrarySession session)
{
    public Task RunAsync()
    {
        console.WriteLine();
        console.MarkupLine("[grey]Empty input returns to the menu.[/]");

        while (true)
        {
            var query = console.Prompt(
                new TextPrompt<string>("[green]Search[/]:").AllowEmpty());

            if (string.IsNullOrWhiteSpace(query)) return Task.CompletedTask;

            // Search once without a cap to know the true match count, then display
            // the capped page. The library is a few hundred games; this is cheap.
            var all = session.Search(query, int.MaxValue);
            var page = all.Take(GameSearch.DefaultLimit).ToArray();

            console.WriteLine();
            HitTable.Render(console, page, all.Count, session.TotalGames);
            console.WriteLine();
        }
    }
}
```

- [ ] **Step 2: Implement `AccountsScreen`**

```csharp
using GameLister.App.Rendering;
using GameLister.Core.Model;
using Spectre.Console;

namespace GameLister.App.Screens;

public sealed class AccountsScreen(IAnsiConsole console, LibrarySession session)
{
    private const string AddManual = "Add a manual account";
    private const string AddGames = "Add games to an account";
    private const string Remove = "Remove an account";
    private const string Back = "Back";

    public Task RunAsync()
    {
        while (true)
        {
            console.WriteLine();
            AccountTable.Render(console, session.Current);
            console.WriteLine();
            console.MarkupLine(
                "[grey]Fetching from Steam and Epic is not available yet - those sources " +
                "land in the next phases.[/]");
            console.WriteLine();

            var choice = console.Prompt(new SelectionPrompt<string>()
                .Title("Accounts")
                .AddChoices(AddManual, AddGames, Remove, Back));

            switch (choice)
            {
                case AddManual:
                    AddManualAccount();
                    break;
                case AddGames:
                    AddGamesToAccount();
                    break;
                case Remove:
                    RemoveAccount();
                    break;
                default:
                    return Task.CompletedTask;
            }
        }
    }

    private void AddManualAccount()
    {
        var name = console.Prompt(new TextPrompt<string>("Account name:").AllowEmpty());
        if (string.IsNullOrWhiteSpace(name)) return;

        Report(session.AddManualAccount(name), $"Added '{name}'.");
    }

    private void AddGamesToAccount()
    {
        var target = PickAccount("Add games to which account?");
        if (target is null) return;

        console.MarkupLine("[grey]Enter game names, one per line. Blank line finishes.[/]");

        var names = new List<string>();
        while (true)
        {
            var line = console.Prompt(new TextPrompt<string>(">").AllowEmpty());
            if (string.IsNullOrWhiteSpace(line)) break;
            names.Add(line.Trim());
        }

        if (names.Count == 0) return;

        // Bulk entry â€” the one item on the v2.1 Todo.md.
        var games = target.Games
            .Concat(names.Select(n => new Game(n)))
            .DistinctBy(g => g.PlatformId ?? g.Name.ToLowerInvariant())
            .ToArray();

        Report(
            session.ReplaceGames(target.Account.Platform, target.Account.Id, games),
            $"Added {names.Count} game(s) to '{target.Account.Name}'.");
    }

    private void RemoveAccount()
    {
        var target = PickAccount("Remove which account?");
        if (target is null) return;

        var confirmed = console.Confirm(
            $"Remove '{Markup.Escape(target.Account.Name)}' and its {target.Games.Count} game(s)?",
            defaultValue: false);

        if (!confirmed) return;

        Report(
            session.RemoveAccount(target.Account.Platform, target.Account.Id),
            $"Removed '{target.Account.Name}'.");
    }

    private AccountLibrary? PickAccount(string title)
    {
        if (session.Current.Accounts.Count == 0)
        {
            console.MarkupLine("[yellow]No accounts yet.[/]");
            return null;
        }

        var choices = session.Current.Accounts
            .Select(a => $"{a.Account.Platform} Â· {a.Account.Name}")
            .Append("Cancel")
            .ToArray();

        var picked = console.Prompt(new SelectionPrompt<string>().Title(title).AddChoices(choices));
        if (picked == "Cancel") return null;

        var index = Array.IndexOf(choices, picked);
        return session.Current.Accounts[index];
    }

    private void Report(Core.Results.Result result, string successMessage)
    {
        if (result.IsSuccess)
            console.MarkupLine($"[green]{Markup.Escape(successMessage)}[/]");
        else
            console.MarkupLine($"[red]{Markup.Escape(result.Error!)}[/]");
    }
}
```

- [ ] **Step 3: Implement `ImportScreen`**

```csharp
using Spectre.Console;

namespace GameLister.App.Screens;

public sealed class ImportScreen(IAnsiConsole console, LibrarySession session)
{
    public Task RunAsync()
    {
        console.WriteLine();
        console.MarkupLine(
            "[grey]Point this at your old GameLister folder - the one containing " +
            "SteamGamesOwned.hahaha69joke. Importing is safe to repeat: it merges, " +
            "and never adds duplicates.[/]");

        var folder = console.Prompt(new TextPrompt<string>("Folder:").AllowEmpty());
        if (string.IsNullOrWhiteSpace(folder)) return Task.CompletedTask;

        var before = session.TotalGames;
        var result = session.ImportFrom(folder);

        if (!result.IsSuccess)
        {
            console.MarkupLine($"[red]{Markup.Escape(result.Error!)}[/]");
            return Task.CompletedTask;
        }

        console.MarkupLine(
            $"[green]Imported.[/] [grey]{session.TotalGames - before} new game(s); " +
            $"{session.Current.Accounts.Count} account(s) total.[/]");

        return Task.CompletedTask;
    }
}
```

- [ ] **Step 4: Implement `AppShell`**

```csharp
using GameLister.App.Screens;
using Spectre.Console;

namespace GameLister.App;

/// <summary>
/// The main menu loop and the single exception boundary for the whole app.
/// </summary>
/// <remarks>
/// v2.1 wrapped every command in its own blanket <c>catch { }</c>, so the real cause of
/// any failure was discarded at the point it was most useful. Here exactly one place
/// catches, and <c>--verbose</c> shows the full exception.
/// </remarks>
public sealed class AppShell(IAnsiConsole console, LibrarySession session, AppOptions options)
{
    private const string Search = "Search all games";
    private const string Accounts = "Browse accounts";
    private const string Import = "Import from previous version";
    private const string Quit = "Quit";

    public async Task RunAsync()
    {
        console.Write(new FigletText("GameLister").Color(Color.SteelBlue));

        while (true)
        {
            console.WriteLine();
            console.MarkupLine(
                $"[grey]{session.Current.Accounts.Count} account(s) Â· " +
                $"{session.TotalGames} game(s)[/]");

            var choice = console.Prompt(new SelectionPrompt<string>()
                .Title("What would you like to do?")
                .AddChoices(Search, Accounts, Import, Quit));

            if (choice == Quit) return;

            try
            {
                await RunScreenAsync(choice);
            }
            catch (Exception exception)
            {
                console.MarkupLine($"[red]{Markup.Escape(exception.Message)}[/]");

                if (options.Verbose)
                    console.WriteException(exception, ExceptionFormats.ShortenPaths);
                else
                    console.MarkupLine("[grey]Run with --verbose for the full error.[/]");
            }
        }
    }

    private Task RunScreenAsync(string choice) => choice switch
    {
        Search => new SearchScreen(console, session).RunAsync(),
        Accounts => new AccountsScreen(console, session).RunAsync(),
        Import => new ImportScreen(console, session).RunAsync(),
        _ => Task.CompletedTask,
    };
}
```

- [ ] **Step 5: Replace `Program.cs`**

```csharp
using GameLister.App;
using GameLister.Core.Storage;
using Spectre.Console;

var options = AppOptions.Parse(args);

try
{
    var session = new LibrarySession(new JsonLibraryStore());
    await new AppShell(AnsiConsole.Console, session, options).RunAsync();
    return 0;
}
catch (Exception exception)
{
    // Startup failures only â€” everything after the shell starts is handled inside it.
    AnsiConsole.MarkupLine($"[red]{Markup.Escape(exception.Message)}[/]");
    if (options.Verbose) AnsiConsole.WriteException(exception);
    return 1;
}
```

- [ ] **Step 6: Verify build and full suite**

Run: `dotnet build` â†’ 0 warnings
Run: `dotnet test` â†’ all pass (60 existing + 18 new)

- [ ] **Step 7: Commit**

```bash
git add src/GameLister.App
git commit -m "feat: add TUI shell with search, accounts and import screens"
```

---

### Task 5: Run against the real library

**Files:**
- Creates nothing committed. Produces a runnable folder for manual testing.

- [ ] **Step 1: Publish a self-contained build to a scratch folder**

```powershell
$out = Join-Path $env:TEMP "gamelister-tryout"
if (Test-Path $out) { Remove-Item $out -Recurse -Force }

dotnet publish src/GameLister.App -c Release -o $out
```

- [ ] **Step 2: Seed it with a COPY of the real v2.1 data**

The importer renames sources to `*.migrated`, so it must never run against the only copy.

```powershell
$source = "E:\Desktop\GameLister v2.1"
Get-ChildItem $source -File |
    Where-Object { $_.Extension -in ".haha69joke", ".hahaha69joke", ".topSecret" } |
    ForEach-Object { Copy-Item $_.FullName $out }
```

- [ ] **Step 3: Run it**

```powershell
& (Join-Path $out "GameLister.exe")
```

Manual acceptance checklist:
- Menu appears with arrow-key navigation; no command phrase is typed anywhere.
- "Import from previous version" against `$out` reports 5 accounts and 236 games.
- Header then reads `5 account(s) Â· 236 game(s)`.
- Searching `elden` puts `ELDEN RING` **first**, not last.
- Searching a typo like `eldne` still finds it.
- Searching nonsense reports "No games matched" and does not clear the screen.
- Results from earlier in the session are still visible after later actions.

- [ ] **Step 4: Confirm the original folder is intact**

```powershell
Get-ChildItem "E:\Desktop\GameLister v2.1" -File | Select-Object Name, Length
```

Expected: all four original files present with unchanged sizes.

---

## Definition of done

- `dotnet run --project src/GameLister.App` opens a navigable menu.
- The real 236-game library imports through the UI and is searchable.
- Best match ranks first; nothing prints 236 rows.
- `Console.Clear()` appears nowhere in the app.
- Full suite green, zero warnings.

## Not in this plan

- **Steam fetch** (spec phase 4) and **Epic OAuth** (spec phase 5). The Accounts screen states plainly that fetching is not available yet rather than offering a dead menu entry.
- **Deleting `GameLister/` and `SteamAPIHandler/`** â€” the v2.1 trees stay until the Steam source has been ported out of them in phase 4.
- **Release packaging and the history purge** (spec phase 6).
