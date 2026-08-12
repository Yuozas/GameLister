# GameLister Foundation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Turn GameLister into a repository that builds from a clone, with a tested core domain, atomic storage, correct search ranking, and the existing 236-game v2.1 library migrated into the new unified format.

**Architecture:** A `GameLister.Core` class library holding the domain (`Platform`, `Game`, `Account`, `AccountLibrary`, `Library`), storage (atomic JSON writes, DPAPI-protected secrets), search ranking, and legacy import. Core references only the BCL, so every behaviour in this plan is testable without a network or a UI. The TUI, Steam client and Epic client are later plans that consume this core.

**Tech Stack:** .NET 10 (`net10.0`), C# 13, xUnit, System.Text.Json, `System.Security.Cryptography.ProtectedData`.

**Spec:** `docs/superpowers/specs/2026-08-12-gamelister-redesign-design.md`

## Global Constraints

- Target framework is `net10.0` for every project. SDK 10.0.400 is installed and verified.
- Every project sets `<Nullable>enable</Nullable>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, `<AnalysisLevel>latest-recommended</AnalysisLevel>`, `<ImplicitUsings>enable</ImplicitUsings>`.
- `GameLister.Core` may reference **only** the BCL plus `System.Security.Cryptography.ProtectedData`. No HTTP, no UI, no Newtonsoft.Json, no `Microsoft.AspNetCore.*`.
- All file paths resolve from `AppContext.BaseDirectory`, **never** the current working directory. This is root cause 5 in the spec and is non-negotiable.
- No `out string badResponse` parameters anywhere. Expected user-correctable outcomes return `Result`/`Result<T>`; unexpected failures throw typed exceptions.
- No `async void` anywhere. Async members return `Task` or `Task<T>`.
- **Committed test fixtures must never contain real Steam account names or SteamID64 values.** The repository is public. Use anonymized fixtures; real-data verification runs locally and is not committed.
- Serialization is System.Text.Json with `PropertyNameCaseInsensitive = true` when reading legacy files (they were written by Newtonsoft in PascalCase).
- Commit after every task. Commit messages use Conventional Commits (`feat:`, `fix:`, `test:`, `chore:`).

---

## File Structure

**Created in this plan:**

| Path | Responsibility |
|---|---|
| `Directory.Build.props` | Shared MSBuild properties for all projects (framework, nullable, warnings-as-errors) |
| `GameLister.sln` | Solution file |
| `.gitignore` | Replaced with standard .NET ignores; no longer excludes sln/csproj |
| `.github/workflows/ci.yml` | Build + test on push |
| `src/GameLister.Core/GameLister.Core.csproj` | Core library project |
| `src/GameLister.Core/Results/Result.cs` | `Result` and `Result<T>` â€” makes success-as-error unrepresentable |
| `src/GameLister.Core/Model/Platform.cs` | `Platform` enum |
| `src/GameLister.Core/Model/Game.cs` | `Game` record |
| `src/GameLister.Core/Model/Account.cs` | `Account` record, identity `(Platform, Id)` |
| `src/GameLister.Core/Model/AccountLibrary.cs` | `AccountLibrary` record |
| `src/GameLister.Core/Model/Library.cs` | `Library` aggregate + merge operations |
| `src/GameLister.Core/Search/Levenshtein.cs` | Edit distance + similarity, bugs fixed |
| `src/GameLister.Core/Search/StringMatching.cs` | Normalisation and all-words matching |
| `src/GameLister.Core/Search/SearchHit.cs` | One ranked result |
| `src/GameLister.Core/Search/GameSearch.cs` | Ranking across the whole library |
| `src/GameLister.Core/Storage/AppPaths.cs` | Exe-relative path resolution |
| `src/GameLister.Core/Storage/LibraryStorageException.cs` | Typed storage failure |
| `src/GameLister.Core/Storage/ILibraryStore.cs` | Storage interface |
| `src/GameLister.Core/Storage/JsonLibraryStore.cs` | Atomic JSON persistence |
| `src/GameLister.Core/Secrets/AppSecrets.cs` | Secrets record (Steam key, Epic tokens) |
| `src/GameLister.Core/Secrets/ISecretStore.cs` | Secret storage interface |
| `src/GameLister.Core/Secrets/DpapiSecretStore.cs` | DPAPI-protected secret persistence |
| `src/GameLister.Core/Migration/LegacyModels.cs` | DTOs matching the v2.1 on-disk shape |
| `src/GameLister.Core/Migration/LegacyImporter.cs` | v2.1 â†’ `Library` import, idempotent |
| `tests/GameLister.Tests/GameLister.Tests.csproj` | Test project |
| `tests/GameLister.Tests/**` | Test files, one per production concern |

**Deleted in this plan:** nothing. The old `GameLister/` and `SteamAPIHandler/` trees stay untouched until the TUI plan replaces them, so the repository never sits in a non-working state.

---

### Task 1: Buildable skeleton and CI

The repository currently cannot be built from a clone: `.gitignore` excludes `GameLister.sln` and both `.csproj` files. This task fixes that and proves it with CI.

**Files:**
- Create: `Directory.Build.props`
- Create: `GameLister.sln`
- Create: `src/GameLister.Core/GameLister.Core.csproj`
- Create: `tests/GameLister.Tests/GameLister.Tests.csproj`
- Create: `.github/workflows/ci.yml`
- Modify: `.gitignore` (full replacement)
- Test: `tests/GameLister.Tests/SmokeTest.cs`

**Interfaces:**
- Consumes: nothing.
- Produces: a solution where `dotnet build` and `dotnet test` both succeed from a clean clone. Later tasks add files to `src/GameLister.Core/` and `tests/GameLister.Tests/`; both projects glob `**/*.cs` by SDK default, so no csproj edits are needed to add files.

- [ ] **Step 1: Replace `.gitignore`**

The current file excludes the build files. Replace its entire contents with:

```gitignore
# Build results
[Bb]in/
[Oo]bj/
[Dd]ebug/
[Rr]elease/
artifacts/

# Visual Studio
.vs/
*.user
*.suo

# Rider
.idea/

# GameLister runtime data â€” never commit real libraries or secrets
library.json
secrets.dat
*.haha69joke
*.hahaha69joke
*.topSecret
*.migrated
```

Note what is *no longer* ignored: `GameLister.sln`, `GameLister/GameLister.csproj`, `SteamAPIHandler/SteamAPIClient.csproj`.

- [ ] **Step 2: Create `Directory.Build.props`**

```xml
<Project>
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <LangVersion>latest</LangVersion>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <AnalysisLevel>latest-recommended</AnalysisLevel>
    <EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>
  </PropertyGroup>
</Project>
```

- [ ] **Step 3: Create the two projects and the solution**

```bash
dotnet new classlib -o src/GameLister.Core -n GameLister.Core
dotnet new xunit    -o tests/GameLister.Tests -n GameLister.Tests
rm src/GameLister.Core/Class1.cs
rm tests/GameLister.Tests/UnitTest1.cs
dotnet new sln -n GameLister
dotnet sln add src/GameLister.Core/GameLister.Core.csproj
dotnet sln add tests/GameLister.Tests/GameLister.Tests.csproj
dotnet add tests/GameLister.Tests/GameLister.Tests.csproj reference src/GameLister.Core/GameLister.Core.csproj
```

Then remove the `<TargetFramework>`, `<Nullable>` and `<ImplicitUsings>` lines from both generated `.csproj` files â€” `Directory.Build.props` now supplies them, and leaving duplicates in the csproj silently overrides the shared settings.

- [ ] **Step 4: Write the smoke test**

This proves the harness runs and that warnings-as-errors did not break the build. It is deliberately trivial.

```csharp
namespace GameLister.Tests;

public class SmokeTest
{
    [Fact]
    public void TestHarnessRuns() => Assert.True(true);
}
```

- [ ] **Step 5: Verify build and test both succeed**

Run: `dotnet build` then `dotnet test`
Expected: build succeeds with zero warnings; one test passes.

If the build fails with warnings-as-errors on a generated file, fix the file â€” do not relax the setting.

- [ ] **Step 6: Create the CI workflow**

```yaml
name: CI

on:
  push:
    branches: [main]
  pull_request:

jobs:
  build:
    runs-on: windows-latest
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-dotnet@v4
        with:
          dotnet-version: '10.0.x'
      - run: dotnet restore
      - run: dotnet build --no-restore --configuration Release
      - run: dotnet test --no-build --configuration Release --verbosity normal
```

`windows-latest` is required: `DpapiSecretStore` (Task 8) is Windows-only and its tests will not run elsewhere.

- [ ] **Step 7: Verify a clean clone builds**

```powershell
git add -A
git commit -m "chore: add solution, shared build props, CI; stop ignoring build files"

$check = Join-Path $env:TEMP "gamelister-clonetest"
if (Test-Path $check) { Remove-Item $check -Recurse -Force }
git clone . $check
Push-Location $check
dotnet build
dotnet test
Pop-Location
Remove-Item $check -Recurse -Force
```

Expected: both succeed. This is the check that the repository's headline defect â€” not building from a clone â€” is actually fixed. Run it against a real clone, not the working tree; the working tree can build from files that were never committed.

---

### Task 2: Result type

`out string badResponse` gave success and failure a shared representation, which is why all six call sites tested it wrongly and identically. This type makes that bug unwritable.

**Files:**
- Create: `src/GameLister.Core/Results/Result.cs`
- Test: `tests/GameLister.Tests/Results/ResultTests.cs`

**Interfaces:**
- Consumes: nothing.
- Produces: `Result` with `IsSuccess`, `Error` (non-null only on failure), `Result.Success()`, `Result.Failure(string)`. `Result<T>` with `Value` (throws if accessed on failure), `Result<T>.Success(T)`, `Result<T>.Failure(string)`. Used by `Library` merge (Task 3), `JsonLibraryStore` (Task 7) and `LegacyImporter` (Task 9).

- [ ] **Step 1: Write the failing tests**

```csharp
using GameLister.Core.Results;

namespace GameLister.Tests.Results;

public class ResultTests
{
    [Fact]
    public void Success_HasNoError()
    {
        var result = Result.Success();
        Assert.True(result.IsSuccess);
        Assert.Null(result.Error);
    }

    [Fact]
    public void Failure_CarriesError()
    {
        var result = Result.Failure("no such account");
        Assert.False(result.IsSuccess);
        Assert.Equal("no such account", result.Error);
    }

    [Fact]
    public void Failure_RejectsEmptyError()
    {
        // An empty error string is exactly the v2.1 bug: indistinguishable from success.
        Assert.Throws<ArgumentException>(() => Result.Failure(""));
    }

    [Fact]
    public void GenericSuccess_ExposesValue()
    {
        var result = Result<int>.Success(42);
        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Value);
    }

    [Fact]
    public void GenericFailure_ThrowsOnValueAccess()
    {
        var result = Result<int>.Failure("nope");
        Assert.False(result.IsSuccess);
        Assert.Throws<InvalidOperationException>(() => _ = result.Value);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test --filter FullyQualifiedName~ResultTests`
Expected: FAIL â€” `Result` does not exist.

- [ ] **Step 3: Implement**

```csharp
namespace GameLister.Core.Results;

public readonly record struct Result
{
    public bool IsSuccess { get; }
    public string? Error { get; }

    private Result(bool isSuccess, string? error)
    {
        IsSuccess = isSuccess;
        Error = error;
    }

    public static Result Success() => new(true, null);

    public static Result Failure(string error)
    {
        if (string.IsNullOrWhiteSpace(error))
            throw new ArgumentException("A failure must carry a non-empty error.", nameof(error));
        return new Result(false, error);
    }
}

public readonly record struct Result<T>
{
    private readonly T? _value;

    public bool IsSuccess { get; }
    public string? Error { get; }

    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException($"Cannot read Value of a failed result: {Error}");

    private Result(bool isSuccess, T? value, string? error)
    {
        IsSuccess = isSuccess;
        _value = value;
        Error = error;
    }

    public static Result<T> Success(T value) => new(true, value, null);

    public static Result<T> Failure(string error)
    {
        if (string.IsNullOrWhiteSpace(error))
            throw new ArgumentException("A failure must carry a non-empty error.", nameof(error));
        return new Result<T>(false, default, error);
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test --filter FullyQualifiedName~ResultTests`
Expected: PASS (5 tests).

- [ ] **Step 5: Commit**

```bash
git add src/GameLister.Core/Results tests/GameLister.Tests/Results
git commit -m "feat: add Result type replacing out-string-badResponse convention"
```

---

### Task 3: Domain model

**Files:**
- Create: `src/GameLister.Core/Model/Platform.cs`
- Create: `src/GameLister.Core/Model/Game.cs`
- Create: `src/GameLister.Core/Model/Account.cs`
- Create: `src/GameLister.Core/Model/AccountLibrary.cs`
- Create: `src/GameLister.Core/Model/Library.cs`
- Test: `tests/GameLister.Tests/Model/LibraryTests.cs`

**Interfaces:**
- Consumes: `Result` from Task 2.
- Produces:
  - `enum Platform { Manual, Steam, Epic }`
  - `record Game(string Name, string? PlatformId = null)`
  - `record Account(Platform Platform, string Id, string Name)`
  - `record AccountLibrary(Account Account, IReadOnlyList<Game> Games)`
  - `Library` with `IReadOnlyList<AccountLibrary> Accounts`, and methods `WithAccount(Account) : Result<Library>`, `WithoutAccount(Platform, string id) : Result<Library>`, `WithGames(Platform, string id, IReadOnlyList<Game>) : Result<Library>`, `Merge(Library other) : Library`.
  - Used by every later task and by the TUI/source plans.

- [ ] **Step 1: Write the failing tests**

```csharp
using GameLister.Core.Model;

namespace GameLister.Tests.Model;

public class LibraryTests
{
    private static Account Steam(string id, string name) => new(Platform.Steam, id, name);

    [Fact]
    public void WithAccount_AddsAccount()
    {
        var library = new Library().WithAccount(Steam("76561190000000001", "main_account")).Value;
        Assert.Single(library.Accounts);
        Assert.Equal("main_account", library.Accounts[0].Account.Name);
        Assert.Empty(library.Accounts[0].Games);
    }

    [Fact]
    public void WithAccount_RejectsDuplicateIdentity()
    {
        var library = new Library().WithAccount(Steam("123", "a")).Value;
        var result = library.WithAccount(Steam("123", "different name"));
        Assert.False(result.IsSuccess);
        Assert.Contains("already exists", result.Error);
    }

    [Fact]
    public void WithAccount_AllowsSameNameOnDifferentPlatforms()
    {
        // v2.1 keyed accounts by name alone and could not express this.
        var result = new Library()
            .WithAccount(new Account(Platform.Steam, "123", "yuozas")).Value
            .WithAccount(new Account(Platform.Epic, "abc", "yuozas"));

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Accounts.Count);
    }

    [Fact]
    public void WithGames_ReplacesGamesForThatAccount()
    {
        var library = new Library().WithAccount(Steam("123", "a")).Value
            .WithGames(Platform.Steam, "123", [new Game("Elden Ring", "1245620")]).Value;

        Assert.Single(library.Accounts[0].Games);
        Assert.Equal("Elden Ring", library.Accounts[0].Games[0].Name);
    }

    [Fact]
    public void WithGames_FailsForUnknownAccount()
    {
        var result = new Library().WithGames(Platform.Steam, "nope", [new Game("x")]);
        Assert.False(result.IsSuccess);
        Assert.Contains("no such account", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void WithoutAccount_RemovesAccount()
    {
        var library = new Library().WithAccount(Steam("123", "a")).Value
            .WithoutAccount(Platform.Steam, "123").Value;
        Assert.Empty(library.Accounts);
    }

    [Fact]
    public void Merge_IsIdempotent()
    {
        // Re-importing the same data must not duplicate anything.
        var source = new Library().WithAccount(Steam("123", "a")).Value
            .WithGames(Platform.Steam, "123", [new Game("Elden Ring")]).Value;

        var merged = source.Merge(source);

        Assert.Single(merged.Accounts);
        Assert.Single(merged.Accounts[0].Games);
    }

    [Fact]
    public void Merge_UnionsGamesForSameAccount()
    {
        var a = new Library().WithAccount(Steam("123", "a")).Value
            .WithGames(Platform.Steam, "123", [new Game("Elden Ring")]).Value;
        var b = new Library().WithAccount(Steam("123", "a")).Value
            .WithGames(Platform.Steam, "123", [new Game("VRChat")]).Value;

        var merged = a.Merge(b);

        Assert.Single(merged.Accounts);
        Assert.Equal(2, merged.Accounts[0].Games.Count);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test --filter FullyQualifiedName~LibraryTests`
Expected: FAIL â€” types do not exist.

- [ ] **Step 3: Implement the records**

`Model/Platform.cs`:

```csharp
namespace GameLister.Core.Model;

public enum Platform
{
    Manual = 0,
    Steam = 1,
    Epic = 2,
}
```

`Model/Game.cs`:

```csharp
namespace GameLister.Core.Model;

/// <param name="PlatformId">
/// Steam appid or Epic catalogItemId. Null for manually entered games.
/// Present so dedup can key on a stable id instead of a display title.
/// </param>
public sealed record Game(string Name, string? PlatformId = null);
```

`Model/Account.cs`:

```csharp
namespace GameLister.Core.Model;

/// <summary>
/// Identity is (Platform, Id) â€” never Name. v2.1 keyed on Name alone, which
/// could not represent the same display name on two platforms.
/// For Manual accounts, Id is the account name.
/// </summary>
public sealed record Account(Platform Platform, string Id, string Name);
```

`Model/AccountLibrary.cs`:

```csharp
namespace GameLister.Core.Model;

public sealed record AccountLibrary(Account Account, IReadOnlyList<Game> Games);
```

- [ ] **Step 4: Implement `Library`**

```csharp
using GameLister.Core.Results;

namespace GameLister.Core.Model;

public sealed class Library
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    public IReadOnlyList<AccountLibrary> Accounts { get; init; } = [];

    public AccountLibrary? Find(Platform platform, string id) =>
        Accounts.FirstOrDefault(a => a.Account.Platform == platform && a.Account.Id == id);

    public Result<Library> WithAccount(Account account)
    {
        if (string.IsNullOrWhiteSpace(account.Id))
            return Result<Library>.Failure("Account id must not be empty.");
        if (string.IsNullOrWhiteSpace(account.Name))
            return Result<Library>.Failure("Account name must not be empty.");
        if (Find(account.Platform, account.Id) is not null)
            return Result<Library>.Failure(
                $"Account '{account.Name}' already exists on {account.Platform}.");

        return Result<Library>.Success(With([.. Accounts, new AccountLibrary(account, [])]));
    }

    public Result<Library> WithoutAccount(Platform platform, string id)
    {
        if (Find(platform, id) is null)
            return Result<Library>.Failure($"No such account on {platform}.");

        return Result<Library>.Success(With(
            [.. Accounts.Where(a => !(a.Account.Platform == platform && a.Account.Id == id))]));
    }

    public Result<Library> WithGames(Platform platform, string id, IReadOnlyList<Game> games)
    {
        if (Find(platform, id) is null)
            return Result<Library>.Failure($"No such account on {platform}.");

        // Match on identity explicitly. AccountLibrary is a record, so `==` would be
        // value equality â€” correct only by accident, and silently wrong the moment
        // two accounts could compare equal.
        return Result<Library>.Success(With(
        [
            .. Accounts.Select(a =>
                a.Account.Platform == platform && a.Account.Id == id
                    ? a with { Games = games }
                    : a)
        ]));
    }

    /// <summary>
    /// Union by (Platform, Id) for accounts and by game identity for games.
    /// Idempotent: merging a library with itself is a no-op.
    /// </summary>
    public Library Merge(Library other)
    {
        var merged = Accounts.ToList();

        foreach (var incoming in other.Accounts)
        {
            var index = merged.FindIndex(a =>
                a.Account.Platform == incoming.Account.Platform &&
                a.Account.Id == incoming.Account.Id);

            if (index < 0)
            {
                merged.Add(incoming);
                continue;
            }

            var games = merged[index].Games
                .UnionBy(incoming.Games, GameKey)
                .ToArray();

            merged[index] = merged[index] with { Games = games };
        }

        return With(merged);
    }

    /// <summary>
    /// Prefer PlatformId when present; fall back to case-insensitive name.
    /// </summary>
    private static string GameKey(Game game) =>
        game.PlatformId ?? game.Name.ToLowerInvariant();

    private Library With(IReadOnlyList<AccountLibrary> accounts) =>
        new() { SchemaVersion = SchemaVersion, Accounts = accounts };
}
```

- [ ] **Step 5: Run tests to verify they pass**

Run: `dotnet test --filter FullyQualifiedName~LibraryTests`
Expected: PASS (8 tests).

- [ ] **Step 6: Commit**

```bash
git add src/GameLister.Core/Model tests/GameLister.Tests/Model
git commit -m "feat: add unified Library domain model keyed by (Platform, Id)"
```

---

### Task 4: Levenshtein, with both bugs fixed

The v2.1 implementation has two defects that are masked by early returns in its only caller, so they never surfaced â€” but they are wrong for any direct use, and the new search calls the distance function directly.

**Files:**
- Create: `src/GameLister.Core/Search/Levenshtein.cs`
- Test: `tests/GameLister.Tests/Search/LevenshteinTests.cs`

**Interfaces:**
- Consumes: nothing.
- Produces: `Levenshtein.Distance(string a, string b, bool ignoreCase = true) : int` and `Levenshtein.Similarity(string a, string b) : double` returning 0.0â€“1.0. Consumed by `GameSearch` (Task 6).

- [ ] **Step 1: Write the failing tests**

```csharp
using GameLister.Core.Search;

namespace GameLister.Tests.Search;

public class LevenshteinTests
{
    [Fact]
    public void Distance_IdenticalStrings_IsZero()
    {
        // v2.1 GameLister/Extensions/Levenshtein.cs:35-36 returned 1 here.
        Assert.Equal(0, Levenshtein.Distance("Elden Ring", "Elden Ring"));
    }

    [Fact]
    public void Distance_EmptySource_IsTargetLength()
    {
        // v2.1 returned 0 for any empty input, claiming "" and "abc" are identical.
        Assert.Equal(3, Levenshtein.Distance("", "abc"));
        Assert.Equal(3, Levenshtein.Distance("abc", ""));
    }

    [Fact]
    public void Distance_BothEmpty_IsZero() => Assert.Equal(0, Levenshtein.Distance("", ""));

    [Theory]
    [InlineData("kitten", "sitting", 3)]
    [InlineData("flaw", "lawn", 2)]
    [InlineData("elden", "eldan", 1)]
    public void Distance_KnownPairs(string a, string b, int expected)
        => Assert.Equal(expected, Levenshtein.Distance(a, b));

    [Fact]
    public void Distance_IgnoresCaseByDefault()
        => Assert.Equal(0, Levenshtein.Distance("ELDEN RING", "elden ring"));

    [Fact]
    public void Distance_RespectsCaseWhenAsked()
        => Assert.Equal(2, Levenshtein.Distance("AB", "ab", ignoreCase: false));

    [Fact]
    public void Similarity_IdenticalStrings_IsOne()
        => Assert.Equal(1.0, Levenshtein.Similarity("Elden Ring", "Elden Ring"));

    [Fact]
    public void Similarity_CompletelyDifferent_IsZero()
        => Assert.Equal(0.0, Levenshtein.Similarity("abc", "xyz"));

    [Fact]
    public void Similarity_IsSymmetric()
        => Assert.Equal(
            Levenshtein.Similarity("elden", "eldenring"),
            Levenshtein.Similarity("eldenring", "elden"),
            precision: 10);

    [Fact]
    public void Similarity_CloserStringScoresHigher()
        => Assert.True(
            Levenshtein.Similarity("elden", "eldan") >
            Levenshtein.Similarity("elden", "zzzzz"));
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test --filter FullyQualifiedName~LevenshteinTests`
Expected: FAIL â€” `Levenshtein` does not exist.

- [ ] **Step 3: Implement**

Note the two deliberate departures from v2.1, marked in comments so the fix is not silently re-broken later.

```csharp
namespace GameLister.Core.Search;

public static class Levenshtein
{
    /// <summary>
    /// Edit distance between two strings.
    /// </summary>
    /// <remarks>
    /// Two v2.1 defects are fixed here:
    /// identical strings returned 1 instead of 0, and any empty input
    /// returned 0 (claiming "" and "abc" are identical) instead of the
    /// other string's length.
    /// </remarks>
    public static int Distance(string a, string b, bool ignoreCase = true)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);

        if (a.Length == 0) return b.Length;
        if (b.Length == 0) return a.Length;

        if (ignoreCase)
        {
            a = a.ToLowerInvariant();
            b = b.ToLowerInvariant();
        }

        if (string.Equals(a, b, StringComparison.Ordinal)) return 0;

        // Two rows are enough; the full matrix is never needed.
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];

        for (var j = 0; j <= b.Length; j++)
            previous[j] = j;

        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(
                    Math.Min(current[j - 1] + 1, previous[j] + 1),
                    previous[j - 1] + cost);
            }
            (previous, current) = (current, previous);
        }

        return previous[b.Length];
    }

    /// <summary>
    /// Similarity from 0.0 (nothing in common) to 1.0 (identical), case-insensitive.
    /// </summary>
    public static double Similarity(string a, string b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);

        if (a.Length == 0 && b.Length == 0) return 1.0;

        var longest = Math.Max(a.Length, b.Length);
        if (longest == 0) return 1.0;

        return 1.0 - (Distance(a, b) / (double)longest);
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test --filter FullyQualifiedName~LevenshteinTests`
Expected: PASS (13 test cases).

- [ ] **Step 5: Commit**

```bash
git add src/GameLister.Core/Search/Levenshtein.cs tests/GameLister.Tests/Search/LevenshteinTests.cs
git commit -m "fix: correct Levenshtein distance for identical and empty strings"
```

---

### Task 5: String matching helpers

**Files:**
- Create: `src/GameLister.Core/Search/StringMatching.cs`
- Test: `tests/GameLister.Tests/Search/StringMatchingTests.cs`

**Interfaces:**
- Consumes: nothing.
- Produces: `StringMatching.Normalize(string) : string` and `StringMatching.AllWordsExist(string haystack, string needle) : bool`. Consumed by `GameSearch` (Task 6).

- [ ] **Step 1: Write the failing tests**

```csharp
using GameLister.Core.Search;

namespace GameLister.Tests.Search;

public class StringMatchingTests
{
    [Theory]
    [InlineData("Elden   Ring", "elden ring")]
    [InlineData("Half-Life: Alyx", "half life alyx")]
    [InlineData("  Portal 2  ", "portal 2")]
    [InlineData("S.T.A.L.K.E.R.", "s t a l k e r")]
    public void Normalize_CollapsesPunctuationAndWhitespace(string input, string expected)
        => Assert.Equal(expected, StringMatching.Normalize(input));

    [Fact]
    public void AllWordsExist_MatchesWordsInAnyOrder()
        => Assert.True(StringMatching.AllWordsExist("Elden Ring", "ring elden"));

    [Fact]
    public void AllWordsExist_IsCaseInsensitive()
        => Assert.True(StringMatching.AllWordsExist("Elden Ring", "ELDEN"));

    [Fact]
    public void AllWordsExist_FailsWhenAWordIsMissing()
        => Assert.False(StringMatching.AllWordsExist("Elden Ring", "elden souls"));

    [Fact]
    public void AllWordsExist_EmptyNeedleMatchesNothing()
        => Assert.False(StringMatching.AllWordsExist("Elden Ring", "   "));
}
```

Note the last case is a deliberate behaviour change: v2.1's `AllWordsExist` returned `true` for an empty search term, so an empty query matched every game.

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test --filter FullyQualifiedName~StringMatchingTests`
Expected: FAIL â€” `StringMatching` does not exist.

- [ ] **Step 3: Implement**

```csharp
using System.Text.RegularExpressions;

namespace GameLister.Core.Search;

public static partial class StringMatching
{
    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NonAlphanumeric();

    /// <summary>
    /// Lowercases, replaces every non-alphanumeric run with a single space, and trims.
    /// </summary>
    public static string Normalize(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return NonAlphanumeric().Replace(text.ToLowerInvariant(), " ").Trim();
    }

    /// <summary>
    /// True when every word of <paramref name="needle"/> appears as a whole word
    /// in <paramref name="haystack"/>, in any order.
    /// An empty needle matches nothing â€” v2.1 returned true, so an empty query
    /// matched the entire library.
    /// </summary>
    public static bool AllWordsExist(string haystack, string needle)
    {
        var needleWords = Normalize(needle).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (needleWords.Length == 0) return false;

        var haystackWords = Normalize(haystack)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .ToHashSet(StringComparer.Ordinal);

        return needleWords.All(haystackWords.Contains);
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test --filter FullyQualifiedName~StringMatchingTests`
Expected: PASS (8 test cases).

- [ ] **Step 5: Commit**

```bash
git add src/GameLister.Core/Search/StringMatching.cs tests/GameLister.Tests/Search/StringMatchingTests.cs
git commit -m "feat: add search string normalisation and all-words matching"
```

---

### Task 6: Search ranking

v2.1 ordered results by similarity **ascending** in two places, printed every game in the library with no cap, and put the best match at the very bottom of the output. This task replaces that with tiered ranking, best first.

**Files:**
- Create: `src/GameLister.Core/Search/SearchHit.cs`
- Create: `src/GameLister.Core/Search/GameSearch.cs`
- Test: `tests/GameLister.Tests/Search/GameSearchTests.cs`

**Interfaces:**
- Consumes: `Library`, `Account`, `Game` (Task 3); `Levenshtein` (Task 4); `StringMatching` (Task 5).
- Produces: `enum MatchKind { Exact, StartsWith, Contains, AllWords, Fuzzy }`, `record SearchHit(Game Game, Account Account, MatchKind Kind, double Similarity)`, and `GameSearch.Search(Library library, string query, int limit = 20) : IReadOnlyList<SearchHit>`. Consumed by the TUI plan.

- [ ] **Step 1: Write the failing tests**

```csharp
using GameLister.Core.Model;
using GameLister.Core.Search;

namespace GameLister.Tests.Search;

public class GameSearchTests
{
    private static Library BuildLibrary()
    {
        var library = new Library()
            .WithAccount(new Account(Platform.Steam, "1", "main_account")).Value
            .WithAccount(new Account(Platform.Epic, "2", "yuozas")).Value;

        library = library.WithGames(Platform.Steam, "1",
        [
            new Game("Elden Ring"),
            new Game("Elden Ring: Shadow of the Erdtree"),
            new Game("VRChat"),
            new Game("Human: Fall Flat"),
        ]).Value;

        return library.WithGames(Platform.Epic, "2",
        [
            new Game("Control"),
            new Game("Alan Wake 2"),
        ]).Value;
    }

    [Fact]
    public void Search_ExactMatchRanksFirst()
    {
        var hits = GameSearch.Search(BuildLibrary(), "Elden Ring");
        Assert.Equal("Elden Ring", hits[0].Game.Name);
        Assert.Equal(MatchKind.Exact, hits[0].Kind);
    }

    [Fact]
    public void Search_SpansAllPlatforms()
    {
        // v2.1 could only ever search the lister you had switched into.
        var hits = GameSearch.Search(BuildLibrary(), "control");
        Assert.Single(hits);
        Assert.Equal(Platform.Epic, hits[0].Account.Platform);
    }

    [Fact]
    public void Search_ReportsOwningAccount()
    {
        var hits = GameSearch.Search(BuildLibrary(), "VRChat");
        Assert.Equal("main_account", hits[0].Account.Name);
    }

    [Fact]
    public void Search_PrefixBeatsFuzzy()
    {
        var hits = GameSearch.Search(BuildLibrary(), "elden");
        Assert.All(hits.Take(2), h => Assert.Contains("Elden", h.Game.Name));
    }

    [Fact]
    public void Search_IsCaseAndPunctuationInsensitive()
    {
        var hits = GameSearch.Search(BuildLibrary(), "human fall flat");
        Assert.Equal("Human: Fall Flat", hits[0].Game.Name);
    }

    [Fact]
    public void Search_TypoStillFinds()
    {
        var hits = GameSearch.Search(BuildLibrary(), "eldne ring");
        Assert.Contains(hits, h => h.Game.Name == "Elden Ring");
    }

    [Fact]
    public void Search_RespectsLimit()
    {
        var hits = GameSearch.Search(BuildLibrary(), "a", limit: 2);
        Assert.True(hits.Count <= 2);
    }

    [Fact]
    public void Search_EmptyQueryReturnsNothing()
        => Assert.Empty(GameSearch.Search(BuildLibrary(), "   "));

    [Fact]
    public void Search_OrdersBySimilarityDescendingWithinTier()
    {
        var hits = GameSearch.Search(BuildLibrary(), "elden");
        var similarities = hits.Where(h => h.Kind == MatchKind.Fuzzy)
                               .Select(h => h.Similarity).ToArray();
        Assert.Equal(similarities.OrderByDescending(s => s), similarities);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test --filter FullyQualifiedName~GameSearchTests`
Expected: FAIL â€” `GameSearch` does not exist.

- [ ] **Step 3: Implement `SearchHit`**

```csharp
using GameLister.Core.Model;

namespace GameLister.Core.Search;

/// <summary>Lower values rank higher.</summary>
public enum MatchKind
{
    Exact = 0,
    StartsWith = 1,
    Contains = 2,
    AllWords = 3,
    Fuzzy = 4,
}

public sealed record SearchHit(Game Game, Account Account, MatchKind Kind, double Similarity);
```

- [ ] **Step 4: Implement `GameSearch`**

```csharp
using GameLister.Core.Model;

namespace GameLister.Core.Search;

public static class GameSearch
{
    /// <summary>
    /// Fuzzy hits below this similarity are dropped rather than padding the results
    /// with noise. v2.1 applied no threshold and no cap, so every game in the
    /// library was printed for every query.
    /// </summary>
    private const double FuzzyThreshold = 0.45;

    public const int DefaultLimit = 20;

    public static IReadOnlyList<SearchHit> Search(Library library, string query, int limit = DefaultLimit)
    {
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

        var normalizedQuery = StringMatching.Normalize(query);
        if (normalizedQuery.Length == 0) return [];

        var hits = new List<SearchHit>();

        foreach (var accountLibrary in library.Accounts)
        foreach (var game in accountLibrary.Games)
        {
            var classified = Classify(game.Name, query, normalizedQuery);
            if (classified is null) continue;

            var (kind, similarity) = classified.Value;
            hits.Add(new SearchHit(game, accountLibrary.Account, kind, similarity));
        }

        return
        [
            .. hits
                .OrderBy(h => h.Kind)
                .ThenByDescending(h => h.Similarity)
                .ThenBy(h => h.Game.Name, StringComparer.OrdinalIgnoreCase)
                .Take(limit)
        ];
    }

    private static (MatchKind Kind, double Similarity)? Classify(
        string gameName, string rawQuery, string normalizedQuery)
    {
        var normalizedName = StringMatching.Normalize(gameName);
        var similarity = Levenshtein.Similarity(normalizedName, normalizedQuery);

        if (normalizedName == normalizedQuery)
            return (MatchKind.Exact, 1.0);

        if (normalizedName.StartsWith(normalizedQuery, StringComparison.Ordinal))
            return (MatchKind.StartsWith, similarity);

        if (normalizedName.Contains(normalizedQuery, StringComparison.Ordinal))
            return (MatchKind.Contains, similarity);

        if (StringMatching.AllWordsExist(gameName, rawQuery))
            return (MatchKind.AllWords, similarity);

        return similarity >= FuzzyThreshold ? (MatchKind.Fuzzy, similarity) : null;
    }
}
```

- [ ] **Step 5: Run tests to verify they pass**

Run: `dotnet test --filter FullyQualifiedName~GameSearchTests`
Expected: PASS (9 tests).

If `Search_TypoStillFinds` fails, the threshold is too aggressive for short queries â€” lower `FuzzyThreshold` until it passes, and record the value you settled on in the commit message. Do not delete the test.

- [ ] **Step 6: Commit**

```bash
git add src/GameLister.Core/Search tests/GameLister.Tests/Search
git commit -m "feat: add tiered search ranking, best match first, across all platforms"
```

---

### Task 7: Atomic library storage

v2.1's `SaveFile` used `File.Create`, which truncates the destination before serializing â€” a crash mid-write destroys the library. It also resolved paths against the current working directory, so launching from a shortcut silently created a new empty library.

**Files:**
- Create: `src/GameLister.Core/Storage/AppPaths.cs`
- Create: `src/GameLister.Core/Storage/LibraryStorageException.cs`
- Create: `src/GameLister.Core/Storage/ILibraryStore.cs`
- Create: `src/GameLister.Core/Storage/JsonLibraryStore.cs`
- Test: `tests/GameLister.Tests/Storage/JsonLibraryStoreTests.cs`

**Interfaces:**
- Consumes: `Library` (Task 3).
- Produces: `AppPaths.BaseDirectory/LibraryFile/SecretsFile`, `LibraryStorageException`, `ILibraryStore` with `Load() : Library` and `Save(Library)`, and `JsonLibraryStore(string path)`. Consumed by `LegacyImporter` (Task 9) and the TUI plan.

- [ ] **Step 1: Write the failing tests**

```csharp
using System.Text.Json;
using GameLister.Core.Model;
using GameLister.Core.Storage;

namespace GameLister.Tests.Storage;

public sealed class JsonLibraryStoreTests : IDisposable
{
    private readonly string _directory =
        Directory.CreateTempSubdirectory("gamelister-tests").FullName;

    private string LibraryPath => Path.Combine(_directory, "library.json");

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private static Library SampleLibrary(string gameName) =>
        new Library()
            .WithAccount(new Account(Platform.Steam, "76561190000000001", "main_account")).Value
            .WithGames(Platform.Steam, "76561190000000001", [new Game(gameName, "1245620")]).Value;

    [Fact]
    public void Load_MissingFile_ReturnsEmptyLibrary()
    {
        var store = new JsonLibraryStore(LibraryPath);
        var library = store.Load();
        Assert.Empty(library.Accounts);
        Assert.Equal(Library.CurrentSchemaVersion, library.SchemaVersion);
    }

    [Fact]
    public void SaveThenLoad_RoundTrips()
    {
        var store = new JsonLibraryStore(LibraryPath);
        store.Save(SampleLibrary("Elden Ring"));

        var loaded = store.Load();

        Assert.Single(loaded.Accounts);
        Assert.Equal("main_account", loaded.Accounts[0].Account.Name);
        Assert.Equal(Platform.Steam, loaded.Accounts[0].Account.Platform);
        Assert.Equal("Elden Ring", loaded.Accounts[0].Games[0].Name);
        Assert.Equal("1245620", loaded.Accounts[0].Games[0].PlatformId);
    }

    [Fact]
    public void Save_LeavesNoTempFileBehind()
    {
        var store = new JsonLibraryStore(LibraryPath);
        store.Save(SampleLibrary("Elden Ring"));
        Assert.Empty(Directory.GetFiles(_directory, "*.tmp"));
    }

    [Fact]
    public void Save_FailingMidWrite_LeavesPreviousLibraryIntact()
    {
        var store = new JsonLibraryStore(LibraryPath);
        store.Save(SampleLibrary("Elden Ring"));

        // A game whose name cannot be serialized forces a mid-write failure.
        var poisoned = new Library
        {
            Accounts = [new AccountLibrary(
                new Account(Platform.Steam, "1", "x"),
                new PoisonGameList())],
        };

        Assert.ThrowsAny<Exception>(() => store.Save(poisoned));

        // The original file must be untouched â€” this is what File.Create could not guarantee.
        var reloaded = store.Load();
        Assert.Single(reloaded.Accounts);
        Assert.Equal("Elden Ring", reloaded.Accounts[0].Games[0].Name);
        Assert.Empty(Directory.GetFiles(_directory, "*.tmp"));
    }

    [Fact]
    public void Load_CorruptFile_ThrowsTypedException()
    {
        File.WriteAllText(LibraryPath, "{ this is not json");
        var store = new JsonLibraryStore(LibraryPath);

        var exception = Assert.Throws<LibraryStorageException>(() => store.Load());
        Assert.Contains(LibraryPath, exception.Message);
    }

    /// <summary>A game list that throws while being enumerated during serialization.</summary>
    private sealed class PoisonGameList : IReadOnlyList<Game>
    {
        public Game this[int index] => throw new InvalidOperationException("poison");
        public int Count => 1;
        public IEnumerator<Game> GetEnumerator() => throw new InvalidOperationException("poison");
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
            => GetEnumerator();
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test --filter FullyQualifiedName~JsonLibraryStoreTests`
Expected: FAIL â€” `JsonLibraryStore` does not exist.

- [ ] **Step 3: Implement `AppPaths` and the exception**

`Storage/AppPaths.cs`:

```csharp
namespace GameLister.Core.Storage;

/// <summary>
/// All paths resolve from the executable's own directory, never the current
/// working directory. v2.1 used bare filenames, so launching from a shortcut
/// or another directory silently created a fresh empty library.
/// </summary>
public static class AppPaths
{
    public static string BaseDirectory => AppContext.BaseDirectory;

    public static string LibraryFile => Path.Combine(BaseDirectory, "library.json");

    public static string SecretsFile => Path.Combine(BaseDirectory, "secrets.dat");
}
```

`Storage/LibraryStorageException.cs`:

```csharp
namespace GameLister.Core.Storage;

public sealed class LibraryStorageException : Exception
{
    public LibraryStorageException(string message) : base(message) { }

    public LibraryStorageException(string message, Exception inner) : base(message, inner) { }
}
```

- [ ] **Step 4: Implement the store**

`Storage/ILibraryStore.cs`:

```csharp
using GameLister.Core.Model;

namespace GameLister.Core.Storage;

public interface ILibraryStore
{
    Library Load();

    void Save(Library library);
}
```

`Storage/JsonLibraryStore.cs`:

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;
using GameLister.Core.Model;

namespace GameLister.Core.Storage;

public sealed class JsonLibraryStore : ILibraryStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _path;

    public JsonLibraryStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = path;
    }

    public JsonLibraryStore() : this(AppPaths.LibraryFile) { }

    public Library Load()
    {
        if (!File.Exists(_path)) return new Library();

        try
        {
            var json = File.ReadAllText(_path);
            return JsonSerializer.Deserialize<Library>(json, Options) ?? new Library();
        }
        catch (JsonException exception)
        {
            throw new LibraryStorageException(
                $"'{_path}' is not a valid library file. It has not been modified.", exception);
        }
        catch (IOException exception)
        {
            throw new LibraryStorageException($"Could not read '{_path}'.", exception);
        }
    }

    /// <summary>
    /// Serializes to a temp file, then atomically moves it over the destination.
    /// A failure at any point leaves the existing library untouched â€” v2.1 used
    /// File.Create, which truncated the destination before writing.
    /// </summary>
    public void Save(Library library)
    {
        ArgumentNullException.ThrowIfNull(library);

        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        var temporary = _path + ".tmp";

        try
        {
            var json = JsonSerializer.Serialize(library, Options);
            File.WriteAllText(temporary, json);
            File.Move(temporary, _path, overwrite: true);
        }
        catch
        {
            TryDelete(temporary);
            throw;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (IOException)
        {
            // Best-effort cleanup; the destination is already safe.
        }
    }
}
```

Serializing to a string before touching the filesystem is what makes the poison test pass: a serialization failure happens before any file is created.

- [ ] **Step 5: Run tests to verify they pass**

Run: `dotnet test --filter FullyQualifiedName~JsonLibraryStoreTests`
Expected: PASS (5 tests).

- [ ] **Step 6: Commit**

```bash
git add src/GameLister.Core/Storage tests/GameLister.Tests/Storage
git commit -m "feat: add atomic exe-relative library storage"
```

---

### Task 8: DPAPI secret storage

**Files:**
- Create: `src/GameLister.Core/Secrets/AppSecrets.cs`
- Create: `src/GameLister.Core/Secrets/ISecretStore.cs`
- Create: `src/GameLister.Core/Secrets/DpapiSecretStore.cs`
- Modify: `src/GameLister.Core/GameLister.Core.csproj` (add `System.Security.Cryptography.ProtectedData`)
- Test: `tests/GameLister.Tests/Secrets/DpapiSecretStoreTests.cs`

**Interfaces:**
- Consumes: nothing.
- Produces: `record AppSecrets(string? SteamApiKey, EpicTokens? Epic)`, `record EpicTokens(string AccessToken, string RefreshToken, DateTimeOffset ExpiresAt)`, `ISecretStore` with `Load() : AppSecrets` and `Save(AppSecrets)`, and `DpapiSecretStore(string path)`. `EpicTokens` is consumed by the Epic plan; `SteamApiKey` by the Steam plan.

- [ ] **Step 1: Add the package**

```bash
dotnet add src/GameLister.Core/GameLister.Core.csproj package System.Security.Cryptography.ProtectedData
```

- [ ] **Step 2: Write the failing tests**

```csharp
using System.Runtime.InteropServices;
using GameLister.Core.Secrets;

namespace GameLister.Tests.Secrets;

public sealed class DpapiSecretStoreTests : IDisposable
{
    private readonly string _directory =
        Directory.CreateTempSubdirectory("gamelister-secrets").FullName;

    private string SecretsPath => Path.Combine(_directory, "secrets.dat");

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void Load_MissingFile_ReturnsEmptySecrets()
    {
        var store = new DpapiSecretStore(SecretsPath);
        var secrets = store.Load();
        Assert.Null(secrets.SteamApiKey);
        Assert.Null(secrets.Epic);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsSteamKey()
    {
        var store = new DpapiSecretStore(SecretsPath);
        store.Save(new AppSecrets("ABC123", null));

        Assert.Equal("ABC123", store.Load().SteamApiKey);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsEpicTokens()
    {
        var expiry = DateTimeOffset.UtcNow.AddHours(8);
        var store = new DpapiSecretStore(SecretsPath);
        store.Save(new AppSecrets(null, new EpicTokens("access", "refresh", expiry)));

        var epic = store.Load().Epic;

        Assert.NotNull(epic);
        Assert.Equal("access", epic.AccessToken);
        Assert.Equal("refresh", epic.RefreshToken);
        Assert.Equal(expiry.ToUnixTimeSeconds(), epic.ExpiresAt.ToUnixTimeSeconds());
    }

    [Fact]
    public void SavedFile_DoesNotContainPlaintext()
    {
        var store = new DpapiSecretStore(SecretsPath);
        store.Save(new AppSecrets("SUPERSECRETKEY", null));

        var raw = File.ReadAllBytes(SecretsPath);
        var asText = System.Text.Encoding.UTF8.GetString(raw);

        Assert.DoesNotContain("SUPERSECRETKEY", asText, StringComparison.Ordinal);
    }
}
```

- [ ] **Step 3: Run tests to verify they fail**

Run: `dotnet test --filter FullyQualifiedName~DpapiSecretStoreTests`
Expected: FAIL â€” `DpapiSecretStore` does not exist.

- [ ] **Step 4: Implement**

`Secrets/AppSecrets.cs`:

```csharp
namespace GameLister.Core.Secrets;

public sealed record EpicTokens(string AccessToken, string RefreshToken, DateTimeOffset ExpiresAt)
{
    public bool IsExpired => DateTimeOffset.UtcNow >= ExpiresAt;
}

public sealed record AppSecrets(string? SteamApiKey, EpicTokens? Epic)
{
    public static AppSecrets Empty { get; } = new(null, null);
}
```

`Secrets/ISecretStore.cs`:

```csharp
namespace GameLister.Core.Secrets;

public interface ISecretStore
{
    AppSecrets Load();

    void Save(AppSecrets secrets);
}
```

`Secrets/DpapiSecretStore.cs`:

```csharp
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GameLister.Core.Storage;

namespace GameLister.Core.Secrets;

/// <summary>
/// Secrets are DPAPI-protected under the current Windows user. An Epic refresh
/// token grants access to the account, so it is never written in plaintext.
/// Consequence by design: copying the folder to another machine or user loses
/// the secrets and requires re-authentication.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class DpapiSecretStore : ISecretStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = false };

    private readonly string _path;

    public DpapiSecretStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = path;
    }

    public DpapiSecretStore() : this(AppPaths.SecretsFile) { }

    public AppSecrets Load()
    {
        if (!File.Exists(_path)) return AppSecrets.Empty;

        try
        {
            var protectedBytes = File.ReadAllBytes(_path);
            var plainBytes = ProtectedData.Unprotect(
                protectedBytes, optionalEntropy: null, scope: DataProtectionScope.CurrentUser);

            return JsonSerializer.Deserialize<AppSecrets>(plainBytes, Options) ?? AppSecrets.Empty;
        }
        catch (CryptographicException exception)
        {
            throw new LibraryStorageException(
                $"'{_path}' could not be decrypted. It was likely created by a different " +
                "Windows user or on a different machine. Delete it and re-authenticate.",
                exception);
        }
    }

    public void Save(AppSecrets secrets)
    {
        ArgumentNullException.ThrowIfNull(secrets);

        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        var plainBytes = JsonSerializer.SerializeToUtf8Bytes(secrets, Options);
        var protectedBytes = ProtectedData.Protect(
            plainBytes, optionalEntropy: null, scope: DataProtectionScope.CurrentUser);

        var temporary = _path + ".tmp";

        try
        {
            File.WriteAllBytes(temporary, protectedBytes);
            File.Move(temporary, _path, overwrite: true);
        }
        catch
        {
            if (File.Exists(temporary)) File.Delete(temporary);
            throw;
        }
    }
}
```

- [ ] **Step 5: Run tests to verify they pass**

Run: `dotnet test --filter FullyQualifiedName~DpapiSecretStoreTests`
Expected: PASS (4 tests).

If the build fails with CA1416 (platform compatibility) on the test class, add `[SupportedOSPlatform("windows")]` to the test class as well. Do not suppress the analyzer.

- [ ] **Step 6: Commit**

```bash
git add src/GameLister.Core/Secrets tests/GameLister.Tests/Secrets src/GameLister.Core/GameLister.Core.csproj
git commit -m "feat: add DPAPI-protected secret storage for Steam key and Epic tokens"
```

---

### Task 9: Legacy import

Reads the v2.1 on-disk format into the new `Library`. The v2.1 files were written by Newtonsoft with default PascalCase naming; the shape was confirmed by reading the real file: an array of `{ "Account": { "Name", "Id" }, "Games": [ { "Name" } ] }`.

**Files:**
- Create: `src/GameLister.Core/Migration/LegacyModels.cs`
- Create: `src/GameLister.Core/Migration/LegacyImporter.cs`
- Test: `tests/GameLister.Tests/Migration/LegacyImporterTests.cs`
- Test fixture: `tests/GameLister.Tests/Fixtures/legacy-steam.json`
- Test fixture: `tests/GameLister.Tests/Fixtures/legacy-manual.json`
- Test fixture: `tests/GameLister.Tests/Fixtures/legacy-apikey.json`
- Modify: `tests/GameLister.Tests/GameLister.Tests.csproj` (copy fixtures to output)

**Interfaces:**
- Consumes: `Library`, `Account`, `Game`, `Platform` (Task 3); `Result` (Task 2); `AppSecrets` (Task 8).
- Produces: `LegacyImporter.ImportFrom(string folder, Library existing) : Result<LegacyImportOutcome>` and `record LegacyImportOutcome(Library Library, string? SteamApiKey, int AccountsImported, int GamesImported, IReadOnlyList<string> SourceFiles)`. Consumed by the TUI plan's "Import from previous version" action.

- [ ] **Step 1: Create anonymized fixtures**

**The repository is public.** These fixtures deliberately use fake account names and fake SteamID64 values while preserving the exact structure and the PascalCase property naming of the real files. The real library is verified in Task 10, locally, uncommitted.

`tests/GameLister.Tests/Fixtures/legacy-steam.json`:

```json
[
  {
    "Account": { "Name": "alpha_account", "Id": "76561190000000001" },
    "Games": [
      { "Name": "Virtual Desktop" },
      { "Name": "VRChat" },
      { "Name": "Human: Fall Flat" }
    ]
  },
  {
    "Account": { "Name": "beta_account", "Id": "76561190000000002" },
    "Games": [{ "Name": "Elden Ring" }]
  },
  {
    "Account": { "Name": "gamma_account", "Id": "76561190000000003" },
    "Games": []
  }
]
```

`tests/GameLister.Tests/Fixtures/legacy-manual.json`:

```json
[
  {
    "Account": { "Name": "boxed copies", "Id": null },
    "Games": [{ "Name": "Heroes of Might and Magic III" }]
  }
]
```

`tests/GameLister.Tests/Fixtures/legacy-apikey.json`:

```json
{ "Key": "FAKEAPIKEY0000000000000000000000" }
```

- [ ] **Step 2: Make fixtures copy to output**

Add to `tests/GameLister.Tests/GameLister.Tests.csproj`:

```xml
<ItemGroup>
  <None Update="Fixtures\**\*.json" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

- [ ] **Step 3: Write the failing tests**

```csharp
using GameLister.Core.Migration;
using GameLister.Core.Model;

namespace GameLister.Tests.Migration;

public sealed class LegacyImporterTests : IDisposable
{
    private readonly string _folder =
        Directory.CreateTempSubdirectory("gamelister-legacy").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private void PlaceFixture(string fixtureName, string targetName) =>
        File.Copy(Path.Combine("Fixtures", fixtureName), Path.Combine(_folder, targetName));

    [Fact]
    public void ImportFrom_EmptyFolder_Fails()
    {
        var result = LegacyImporter.ImportFrom(_folder, new Library());
        Assert.False(result.IsSuccess);
        Assert.Contains("no v2.1 data", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ImportFrom_SteamFile_CreatesSteamAccounts()
    {
        PlaceFixture("legacy-steam.json", "SteamGamesOwned.hahaha69joke");

        var outcome = LegacyImporter.ImportFrom(_folder, new Library()).Value;

        Assert.Equal(3, outcome.AccountsImported);
        Assert.Equal(4, outcome.GamesImported);
        Assert.All(outcome.Library.Accounts,
            a => Assert.Equal(Platform.Steam, a.Account.Platform));
    }

    [Fact]
    public void ImportFrom_PreservesSteamIds()
    {
        PlaceFixture("legacy-steam.json", "SteamGamesOwned.hahaha69joke");

        var outcome = LegacyImporter.ImportFrom(_folder, new Library()).Value;

        Assert.NotNull(outcome.Library.Find(Platform.Steam, "76561190000000001"));
    }

    [Fact]
    public void ImportFrom_ManualFile_CreatesManualAccountsKeyedByName()
    {
        PlaceFixture("legacy-manual.json", "GamesOwned.haha69joke");

        var outcome = LegacyImporter.ImportFrom(_folder, new Library()).Value;

        Assert.NotNull(outcome.Library.Find(Platform.Manual, "boxed copies"));
    }

    [Fact]
    public void ImportFrom_ApiKeyFile_ReturnsKey()
    {
        PlaceFixture("legacy-steam.json", "SteamGamesOwned.hahaha69joke");
        PlaceFixture("legacy-apikey.json", "apiKey.topSecret");

        var outcome = LegacyImporter.ImportFrom(_folder, new Library()).Value;

        Assert.Equal("FAKEAPIKEY0000000000000000000000", outcome.SteamApiKey);
    }

    [Fact]
    public void ImportFrom_RenamesSourceFilesToMigrated()
    {
        PlaceFixture("legacy-steam.json", "SteamGamesOwned.hahaha69joke");

        LegacyImporter.ImportFrom(_folder, new Library());

        Assert.False(File.Exists(Path.Combine(_folder, "SteamGamesOwned.hahaha69joke")));
        Assert.True(File.Exists(Path.Combine(_folder, "SteamGamesOwned.hahaha69joke.migrated")));
    }

    [Fact]
    public void ImportFrom_IsIdempotent()
    {
        PlaceFixture("legacy-steam.json", "SteamGamesOwned.hahaha69joke");
        var first = LegacyImporter.ImportFrom(_folder, new Library()).Value;

        // Simulate re-importing the same source folder.
        File.Move(
            Path.Combine(_folder, "SteamGamesOwned.hahaha69joke.migrated"),
            Path.Combine(_folder, "SteamGamesOwned.hahaha69joke"));

        var second = LegacyImporter.ImportFrom(_folder, first.Library).Value;

        Assert.Equal(3, second.Library.Accounts.Count);
        Assert.Equal(4, second.Library.Accounts.Sum(a => a.Games.Count));
    }

    [Fact]
    public void ImportFrom_CorruptFile_FailsWithoutRenaming()
    {
        var path = Path.Combine(_folder, "SteamGamesOwned.hahaha69joke");
        File.WriteAllText(path, "{ not json");

        var result = LegacyImporter.ImportFrom(_folder, new Library());

        Assert.False(result.IsSuccess);
        Assert.True(File.Exists(path));
    }
}
```

- [ ] **Step 4: Run tests to verify they fail**

Run: `dotnet test --filter FullyQualifiedName~LegacyImporterTests`
Expected: FAIL â€” `LegacyImporter` does not exist.

- [ ] **Step 5: Implement the legacy DTOs**

```csharp
namespace GameLister.Core.Migration;

/// <summary>
/// The v2.1 on-disk shape, written by Newtonsoft with default PascalCase naming.
/// These types exist only to read old files and must not be used elsewhere.
/// </summary>
internal sealed record LegacyAccount(string? Name, string? Id);

internal sealed record LegacyGame(string? Name);

internal sealed record LegacyGamesOwner(LegacyAccount? Account, LegacyGame[]? Games);

internal sealed record LegacyProperties(string? Key);
```

- [ ] **Step 6: Implement the importer**

```csharp
using System.Text.Json;
using GameLister.Core.Model;
using GameLister.Core.Results;

namespace GameLister.Core.Migration;

public sealed record LegacyImportOutcome(
    Library Library,
    string? SteamApiKey,
    int AccountsImported,
    int GamesImported,
    IReadOnlyList<string> SourceFiles);

public static class LegacyImporter
{
    private const string SteamFileName = "SteamGamesOwned.hahaha69joke";
    private const string ManualFileName = "GamesOwned.haha69joke";
    private const string ApiKeyFileName = "apiKey.topSecret";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>
    /// Imports a v2.1 data folder into <paramref name="existing"/>.
    /// Idempotent: re-importing the same folder adds no duplicates.
    /// Source files are renamed to *.migrated only after a fully successful read.
    /// </summary>
    public static Result<LegacyImportOutcome> ImportFrom(string folder, Library existing)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        ArgumentNullException.ThrowIfNull(existing);

        if (!Directory.Exists(folder))
            return Result<LegacyImportOutcome>.Failure($"'{folder}' does not exist.");

        var steamPath = Path.Combine(folder, SteamFileName);
        var manualPath = Path.Combine(folder, ManualFileName);
        var apiKeyPath = Path.Combine(folder, ApiKeyFileName);

        var sourceFiles = new List<string>();
        var imported = new Library();

        try
        {
            if (File.Exists(steamPath))
            {
                imported = AddOwners(imported, ReadOwners(steamPath), Platform.Steam);
                sourceFiles.Add(steamPath);
            }

            if (File.Exists(manualPath))
            {
                imported = AddOwners(imported, ReadOwners(manualPath), Platform.Manual);
                sourceFiles.Add(manualPath);
            }
        }
        catch (JsonException exception)
        {
            return Result<LegacyImportOutcome>.Failure(
                $"Could not read v2.1 data: {exception.Message}");
        }

        string? apiKey = null;
        if (File.Exists(apiKeyPath))
        {
            try
            {
                var properties = JsonSerializer.Deserialize<LegacyProperties>(
                    File.ReadAllText(apiKeyPath), Options);
                apiKey = string.IsNullOrWhiteSpace(properties?.Key) ? null : properties.Key;
                sourceFiles.Add(apiKeyPath);
            }
            catch (JsonException)
            {
                // A broken key file must not block a good library import.
            }
        }

        if (sourceFiles.Count == 0)
            return Result<LegacyImportOutcome>.Failure($"Found no v2.1 data in '{folder}'.");

        var merged = existing.Merge(imported);

        foreach (var file in sourceFiles)
            TryRename(file);

        return Result<LegacyImportOutcome>.Success(new LegacyImportOutcome(
            merged,
            apiKey,
            imported.Accounts.Count,
            imported.Accounts.Sum(a => a.Games.Count),
            sourceFiles));
    }

    private static LegacyGamesOwner[] ReadOwners(string path) =>
        JsonSerializer.Deserialize<LegacyGamesOwner[]>(File.ReadAllText(path), Options) ?? [];

    private static Library AddOwners(Library library, LegacyGamesOwner[] owners, Platform platform)
    {
        foreach (var owner in owners)
        {
            var name = owner.Account?.Name;
            if (string.IsNullOrWhiteSpace(name)) continue;

            // Steam accounts carry a SteamID64; manual accounts are keyed by name.
            var id = platform == Platform.Steam
                ? owner.Account?.Id
                : name;

            if (string.IsNullOrWhiteSpace(id)) continue;

            var added = library.WithAccount(new Account(platform, id, name));
            if (!added.IsSuccess) continue;

            var games = (owner.Games ?? [])
                .Select(g => g.Name)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => new Game(n!))
                .ToArray();

            library = added.Value.WithGames(platform, id, games).Value;
        }

        return library;
    }

    private static void TryRename(string path)
    {
        try
        {
            File.Move(path, path + ".migrated", overwrite: true);
        }
        catch (IOException)
        {
            // The import already succeeded; leaving the original in place is safe.
        }
    }
}
```

- [ ] **Step 7: Run tests to verify they pass**

Run: `dotnet test --filter FullyQualifiedName~LegacyImporterTests`
Expected: PASS (8 tests).

- [ ] **Step 8: Run the full suite**

Run: `dotnet test`
Expected: all tests pass, zero warnings.

- [ ] **Step 9: Commit**

```bash
git add src/GameLister.Core/Migration tests/GameLister.Tests/Migration tests/GameLister.Tests/Fixtures tests/GameLister.Tests/GameLister.Tests.csproj
git commit -m "feat: import v2.1 library and API key into unified format"
```

---

### Task 10: Verify against the real v2.1 library

Everything so far is proven against anonymized fixtures. This task proves it against the actual data, which is the only evidence that matters â€” and it produces **no committed artifacts containing real account data**.

**Files:**
- Create: `tools/verify-migration.ps1` (committed; contains no data, only the check)
- Creates no fixtures and commits no output.

**Interfaces:**
- Consumes: `LegacyImporter`, `JsonLibraryStore`, `GameSearch`.
- Produces: a console report. Nothing downstream depends on this task.

- [ ] **Step 1: Write the verification script**

```powershell
# Verifies the real v2.1 library migrates cleanly.
# Prints counts and a redacted preview only â€” never writes account data into the repo.
param(
    [string]$SourceFolder = "E:\Desktop\GameLister v2.1"
)

$ErrorActionPreference = "Stop"

$work = Join-Path $env:TEMP "gamelister-migration-check"
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory -Path $work | Out-Null

# Copy so the real folder is never modified (the importer renames sources to *.migrated).
Get-ChildItem $SourceFolder -File |
    Where-Object { $_.Extension -in ".haha69joke", ".hahaha69joke", ".topSecret" } |
    ForEach-Object { Copy-Item $_.FullName $work }

Write-Host "Source folder : $SourceFolder"
Write-Host "Working copy  : $work"
Write-Host ""

dotnet run --project tools/MigrationCheck -- $work
```

- [ ] **Step 2: Create the check program**

```bash
dotnet new console -o tools/MigrationCheck -n MigrationCheck
dotnet sln add tools/MigrationCheck/MigrationCheck.csproj
dotnet add tools/MigrationCheck/MigrationCheck.csproj reference src/GameLister.Core/GameLister.Core.csproj
```

Replace `tools/MigrationCheck/Program.cs` with:

```csharp
using GameLister.Core.Migration;
using GameLister.Core.Model;
using GameLister.Core.Search;

var folder = args.Length > 0 ? args[0] : ".";

var result = LegacyImporter.ImportFrom(folder, new Library());
if (!result.IsSuccess)
{
    Console.Error.WriteLine($"FAILED: {result.Error}");
    return 1;
}

var outcome = result.Value;
var library = outcome.Library;

Console.WriteLine($"Accounts imported : {outcome.AccountsImported}");
Console.WriteLine($"Games imported    : {outcome.GamesImported}");
Console.WriteLine($"Steam API key     : {(outcome.SteamApiKey is null ? "not found" : "found (not printed)")}");
Console.WriteLine();

foreach (var account in library.Accounts)
{
    // Redact the id: enough to confirm it survived, not enough to publish.
    var id = account.Account.Id;
    var redacted = id.Length > 6 ? $"{id[..4]}...{id[^2..]}" : "***";
    Console.WriteLine($"  {account.Account.Platform,-6} {redacted,-14} {account.Games.Count,4} games");
}

Console.WriteLine();
var hits = GameSearch.Search(library, "elden");
Console.WriteLine($"Search 'elden' -> {hits.Count} hit(s), best first:");
foreach (var hit in hits.Take(5))
    Console.WriteLine($"  [{hit.Kind}] {hit.Game.Name}");

return 0;
```

- [ ] **Step 3: Run the verification**

Run: `pwsh tools/verify-migration.ps1`

Expected, based on the real file as measured on 2026-08-12:
- `Accounts imported : 5`
- `Games imported    : 236`
- `Steam API key     : found (not printed)`
- Five Steam rows with redacted ids and counts `23, 1, 188, 6, 18`

**If the counts do not match, stop and investigate before proceeding.** Do not adjust the expected numbers to match the output.

- [ ] **Step 4: Confirm no real data entered the repository**

```bash
git status --short
git diff --cached --stat
```

Expected: only `tools/verify-migration.ps1` and `tools/MigrationCheck/**` are new. No `.json` fixture changes, no `library.json`, no `*.topSecret`. The `.gitignore` from Task 1 already excludes those, but verify rather than assume.

- [ ] **Step 5: Commit**

```bash
git add tools .gitignore
git commit -m "test: add real-data migration verification tool"
```

---

## Definition of done

- `git clone` followed by `dotnet build` and `dotnet test` succeeds â€” the repository's headline defect is fixed and CI proves it on every push.
- The real 236-game, 5-account v2.1 library migrates with counts verified, and no real account data is committed.
- Search returns best matches first, capped, spanning all platforms in one query.
- A crash mid-save cannot destroy the library.
- Steam key and Epic tokens are encrypted at rest.
- `out string badResponse` and `async void` are structurally impossible in the new core.

## Not in this plan

These are the remaining spec phases, each getting its own plan once this one lands:

- **TUI plan** (spec phase 3) â€” Spectre.Console menus, search screen, account management, and the "Import from previous version" action that calls `LegacyImporter`.
- **Steam plan** (spec phase 4) â€” port and fix the existing client behind `IGameSource`.
- **Epic plan** (spec phase 5) â€” OAuth, library paging, catalog name resolution, filtering. Deliberately last among the sources because its live response format is unverified.
- **Release plan** (spec phase 6) â€” self-contained single-file build, GitHub Release, README rewrite, then the `git-filter-repo` history purge and force-push.

The old `GameLister/` and `SteamAPIHandler/` trees are untouched by this plan and are removed in the TUI plan, once something replaces them.
