# GameLister Steam Source Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Refresh owned games from Steam for all five real accounts â€” concurrently, with progress, honest errors, and one file write at the end instead of 236.

**Architecture:** An `IGameSource` abstraction in Core, implemented by `GameLister.Sources.Steam`. The Steam client takes an injected `HttpClient`, so every behaviour is tested against a stub handler with recorded fixtures and no network. The TUI gains a Settings screen for the API key and a Fetch screen that runs sources concurrently.

**Tech Stack:** .NET 10, System.Text.Json, xUnit, Spectre.Console.

**Spec:** `docs/superpowers/specs/2026-08-12-gamelister-redesign-design.md` (phase 4)
**Depends on:** foundation plan and TUI plan, both complete (90 tests green).

## Global Constraints

All prior constraints hold. Additionally:

- `GameLister.Core` still references only the BCL plus `ProtectedData`. The `IGameSource` abstraction lives in Core; **no HTTP** does.
- `SteamGameSource` takes an injected `HttpClient`. It never news one up â€” v2.1 created a fresh `HttpClient` per request.
- Non-2xx responses read the response body so Steam's own error text reaches the user. v2.1 used `GetStreamAsync`, which discards it.
- A private profile is an **expected outcome**, reported as a warning, not an exception and not a silent zero.
- One account's failure never aborts the run.
- The library is saved **once** after a fetch completes, not once per game.
- Committed fixtures use fake appids and fake SteamID64 values.

---

### Task 1: IGameSource abstraction in Core

**Files:**
- Create: `src/GameLister.Core/Sources/IGameSource.cs`
- Create: `src/GameLister.Core/Sources/GameFetchResult.cs`
- Test: `tests/GameLister.Tests/Sources/GameFetchResultTests.cs`

**Interfaces:**
- Produces:
  - `record GameFetchResult(IReadOnlyList<Game> Games, string? Warning)` with `static GameFetchResult Ok(IReadOnlyList<Game>)` and `static GameFetchResult WithWarning(IReadOnlyList<Game>, string)`.
  - `interface IGameSource { Platform Platform { get; } Task<GameFetchResult> FetchOwnedGamesAsync(Account account, CancellationToken ct); }`

- [ ] **Step 1: Write the failing test**

```csharp
using GameLister.Core.Model;
using GameLister.Core.Sources;

namespace GameLister.Tests.Sources;

public class GameFetchResultTests
{
    [Fact]
    public void Ok_HasNoWarning()
    {
        var result = GameFetchResult.Ok([new Game("Elden Ring")]);
        Assert.Single(result.Games);
        Assert.Null(result.Warning);
    }

    [Fact]
    public void WithWarning_CarriesWarning()
    {
        var result = GameFetchResult.WithWarning([], "profile is private");
        Assert.Empty(result.Games);
        Assert.Equal("profile is private", result.Warning);
    }

    [Fact]
    public void WithWarning_RejectsEmptyWarning()
        => Assert.Throws<ArgumentException>(() => GameFetchResult.WithWarning([], " "));
}
```

- [ ] **Step 2: Run to verify it fails**

Run: `dotnet test --filter FullyQualifiedName~GameFetchResultTests` â†’ FAIL, type missing.

- [ ] **Step 3: Implement**

`Sources/GameFetchResult.cs`:

```csharp
using GameLister.Core.Model;

namespace GameLister.Core.Sources;

/// <param name="Warning">
/// Set when the fetch succeeded but the result is suspicious â€” a private profile, for
/// example. v2.1 returned an empty list in that case with no signal at all, so a
/// private profile was indistinguishable from an account that owns nothing.
/// </param>
public sealed record GameFetchResult(IReadOnlyList<Game> Games, string? Warning)
{
    public static GameFetchResult Ok(IReadOnlyList<Game> games) => new(games, null);

    public static GameFetchResult WithWarning(IReadOnlyList<Game> games, string warning)
    {
        if (string.IsNullOrWhiteSpace(warning))
            throw new ArgumentException("A warning must not be empty.", nameof(warning));

        return new GameFetchResult(games, warning);
    }
}
```

`Sources/IGameSource.cs`:

```csharp
using GameLister.Core.Model;

namespace GameLister.Core.Sources;

public interface IGameSource
{
    Platform Platform { get; }

    /// <summary>Fetches the games owned by <paramref name="account"/>.</summary>
    /// <exception cref="GameSourceException">The fetch failed.</exception>
    Task<GameFetchResult> FetchOwnedGamesAsync(Account account, CancellationToken cancellationToken);
}

/// <summary>A game source failed in a way the user cannot correct inline.</summary>
public class GameSourceException : Exception
{
    public GameSourceException() { }

    public GameSourceException(string message) : base(message) { }

    public GameSourceException(string message, Exception innerException)
        : base(message, innerException) { }
}
```

- [ ] **Step 4: Verify pass and commit**

Run: `dotnet test --filter FullyQualifiedName~GameFetchResultTests` â†’ PASS (3).

```bash
git add src/GameLister.Core/Sources tests/GameLister.Tests/Sources
git commit -m "feat: add IGameSource abstraction with warning-carrying fetch result"
```

---

### Task 2: Steam client

**Files:**
- Create: `src/GameLister.Sources.Steam/GameLister.Sources.Steam.csproj`
- Create: `src/GameLister.Sources.Steam/SteamApiException.cs`
- Create: `src/GameLister.Sources.Steam/SteamId.cs`
- Create: `src/GameLister.Sources.Steam/SteamDtos.cs`
- Create: `src/GameLister.Sources.Steam/SteamGameSource.cs`
- Test: `tests/GameLister.Tests/Sources/SteamIdTests.cs`
- Test: `tests/GameLister.Tests/Sources/SteamGameSourceTests.cs`
- Test: `tests/GameLister.Tests/Sources/StubHttpMessageHandler.cs`
- Fixtures: `tests/GameLister.Tests/Fixtures/steam-owned-games.json`, `steam-private-profile.json`

**Interfaces:**
- Consumes: `IGameSource`, `GameFetchResult`, `Game`, `Account`, `Platform`.
- Produces: `SteamId.IsValid(string) : bool`, `SteamApiException`, `SteamGameSource(HttpClient client, string apiKey)`.

- [ ] **Step 1: Create the project**

```bash
dotnet new classlib -o src/GameLister.Sources.Steam -n GameLister.Sources.Steam
rm src/GameLister.Sources.Steam/Class1.cs
dotnet sln add src/GameLister.Sources.Steam/GameLister.Sources.Steam.csproj
dotnet add src/GameLister.Sources.Steam/GameLister.Sources.Steam.csproj reference src/GameLister.Core/GameLister.Core.csproj
dotnet add tests/GameLister.Tests/GameLister.Tests.csproj reference src/GameLister.Sources.Steam/GameLister.Sources.Steam.csproj
```

Strip the duplicated properties from the generated csproj.

- [ ] **Step 2: Create fixtures**

Fake appids and fake SteamID64s â€” the repository is public.

`tests/GameLister.Tests/Fixtures/steam-owned-games.json`:

```json
{
  "response": {
    "game_count": 3,
    "games": [
      { "appid": 100001, "name": "Terraria", "playtime_forever": 500 },
      { "appid": 100002, "name": "VRChat", "playtime_forever": 12 },
      { "appid": 100003, "name": "Human: Fall Flat", "playtime_forever": 0 }
    ]
  }
}
```

`tests/GameLister.Tests/Fixtures/steam-private-profile.json`:

```json
{ "response": {} }
```

- [ ] **Step 3: Write the stub handler**

```csharp
using System.Net;

namespace GameLister.Tests.Sources;

/// <summary>
/// Returns a canned response and records the URI it was called with, so the client is
/// testable without a network and the built URL can be asserted.
/// </summary>
internal sealed class StubHttpMessageHandler(HttpStatusCode status, string body)
    : HttpMessageHandler
{
    public Uri? LastRequestUri { get; private set; }

    public static StubHttpMessageHandler FromFixture(string fixtureName) =>
        new(HttpStatusCode.OK, File.ReadAllText(Path.Combine("Fixtures", fixtureName)));

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastRequestUri = request.RequestUri;

        return Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent(body),
        });
    }
}
```

- [ ] **Step 4: Write the failing tests**

```csharp
using System.Net;
using GameLister.Core.Model;
using GameLister.Core.Sources;
using GameLister.Sources.Steam;

namespace GameLister.Tests.Sources;

public class SteamIdTests
{
    [Theory]
    [InlineData("76561190000000001")]
    [InlineData("76561190000000002")]
    public void IsValid_AcceptsSteamId64(string id) => Assert.True(SteamId.IsValid(id));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-a-number")]
    [InlineData("123")]
    [InlineData("765611900000000019999")]
    public void IsValid_RejectsGarbage(string id) => Assert.False(SteamId.IsValid(id));
}

public class SteamGameSourceTests
{
    private static Account Account(string id = "76561190000000001")
        => new(Platform.Steam, id, "tester");

    private static SteamGameSource Source(StubHttpMessageHandler handler)
        => new(new HttpClient(handler), "FAKEKEY");

    [Fact]
    public void Platform_IsSteam()
        => Assert.Equal(Platform.Steam,
            Source(StubHttpMessageHandler.FromFixture("steam-private-profile.json")).Platform);

    [Fact]
    public async Task Fetch_ReturnsGamesWithAppIds()
    {
        var source = Source(StubHttpMessageHandler.FromFixture("steam-owned-games.json"));

        var result = await source.FetchOwnedGamesAsync(Account(), CancellationToken.None);

        Assert.Equal(3, result.Games.Count);
        Assert.Null(result.Warning);
        Assert.Equal("Terraria", result.Games[0].Name);
        Assert.Equal("100001", result.Games[0].PlatformId);
    }

    [Fact]
    public async Task Fetch_SendsKeyAndSteamIdInUrl()
    {
        var handler = StubHttpMessageHandler.FromFixture("steam-owned-games.json");

        await Source(handler).FetchOwnedGamesAsync(Account(), CancellationToken.None);

        var url = handler.LastRequestUri!.ToString();
        Assert.Contains("key=FAKEKEY", url, StringComparison.Ordinal);
        Assert.Contains("steamid=76561190000000001", url, StringComparison.Ordinal);
        Assert.Contains("include_appinfo=1", url, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Fetch_PrivateProfile_WarnsInsteadOfSilentZero()
    {
        var source = Source(StubHttpMessageHandler.FromFixture("steam-private-profile.json"));

        var result = await source.FetchOwnedGamesAsync(Account(), CancellationToken.None);

        Assert.Empty(result.Games);
        Assert.NotNull(result.Warning);
        Assert.Contains("private", result.Warning, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Fetch_Forbidden_ThrowsWithSteamsOwnMessage()
    {
        var source = Source(new StubHttpMessageHandler(
            HttpStatusCode.Forbidden, "Access is denied. Check your API key."));

        var exception = await Assert.ThrowsAsync<SteamApiException>(
            () => source.FetchOwnedGamesAsync(Account(), CancellationToken.None));

        // v2.1 used GetStreamAsync, which discarded the body entirely.
        Assert.Contains("Access is denied", exception.Message, StringComparison.Ordinal);
        Assert.Contains("403", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Fetch_MalformedSteamId_ThrowsBeforeAnyRequest()
    {
        var handler = StubHttpMessageHandler.FromFixture("steam-owned-games.json");

        await Assert.ThrowsAsync<SteamApiException>(
            () => Source(handler).FetchOwnedGamesAsync(
                Account("not-a-number"), CancellationToken.None));

        // v2.1 called long.Parse mid-fetch and let the blanket catch swallow it.
        Assert.Null(handler.LastRequestUri);
    }

    [Fact]
    public async Task Fetch_GarbageJson_ThrowsTypedException()
    {
        var source = Source(new StubHttpMessageHandler(HttpStatusCode.OK, "not json at all"));

        await Assert.ThrowsAsync<SteamApiException>(
            () => source.FetchOwnedGamesAsync(Account(), CancellationToken.None));
    }
}
```

- [ ] **Step 5: Run to verify they fail**

Run: `dotnet test --filter FullyQualifiedName~Steam` â†’ FAIL, types missing.

- [ ] **Step 6: Implement**

`SteamApiException.cs`:

```csharp
using GameLister.Core.Sources;

namespace GameLister.Sources.Steam;

public sealed class SteamApiException : GameSourceException
{
    public SteamApiException() { }

    public SteamApiException(string message) : base(message) { }

    public SteamApiException(string message, Exception innerException)
        : base(message, innerException) { }
}
```

`SteamId.cs`:

```csharp
namespace GameLister.Sources.Steam;

public static class SteamId
{
    /// <summary>
    /// A SteamID64 is a 17-digit number. Validating at account-creation time means a
    /// bad id is rejected when typed, rather than throwing from long.Parse mid-fetch
    /// as it did in v2.1.
    /// </summary>
    public static bool IsValid(string? id) =>
        !string.IsNullOrWhiteSpace(id)
        && id.Length == 17
        && id.All(char.IsAsciiDigit);
}
```

`SteamDtos.cs`:

```csharp
using System.Text.Json.Serialization;

namespace GameLister.Sources.Steam;

internal sealed class SteamOwnedGamesRoot
{
    [JsonPropertyName("response")]
    public SteamOwnedGamesResponse? Response { get; init; }
}

internal sealed class SteamOwnedGamesResponse
{
    // Nullable on purpose: Steam returns {"response":{}} for a private profile, and
    // absent is meaningfully different from zero.
    [JsonPropertyName("game_count")]
    public int? GameCount { get; init; }

    [JsonPropertyName("games")]
    public IReadOnlyList<SteamGameDto>? Games { get; init; }
}

internal sealed class SteamGameDto
{
    [JsonPropertyName("appid")]
    public long AppId { get; init; }

    [JsonPropertyName("name")]
    public string Name { get; init; } = string.Empty;
}
```

`SteamGameSource.cs`:

```csharp
using System.Globalization;
using System.Net;
using System.Text.Json;
using GameLister.Core.Model;
using GameLister.Core.Sources;

namespace GameLister.Sources.Steam;

/// <summary>
/// Reads owned games from the Steam Web API.
/// </summary>
/// <remarks>
/// Differences from v2.1, all of which were real defects:
/// the HttpClient is injected rather than constructed per request; non-2xx responses
/// read the body so Steam's own error text survives; the SteamID64 is validated before
/// any request instead of throwing from long.Parse mid-fetch; and a private profile is
/// reported rather than returning an empty list indistinguishable from success.
/// </remarks>
public sealed class SteamGameSource : IGameSource
{
    private const string BaseUrl = "https://api.steampowered.com/IPlayerService/GetOwnedGames/v1/";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly HttpClient _client;
    private readonly string _apiKey;

    public SteamGameSource(HttpClient client, string apiKey)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);

        _client = client;
        _apiKey = apiKey;
    }

    public Platform Platform => Platform.Steam;

    public async Task<GameFetchResult> FetchOwnedGamesAsync(
        Account account, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);

        if (!SteamId.IsValid(account.Id))
            throw new SteamApiException(
                $"'{account.Name}' has an invalid Steam id ('{account.Id}'). " +
                "A SteamID64 is 17 digits.");

        using var response = await _client
            .GetAsync(BuildUrl(account.Id), cancellationToken)
            .ConfigureAwait(false);

        var body = await response.Content
            .ReadAsStringAsync(cancellationToken)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
            throw new SteamApiException(BuildHttpError(response.StatusCode, body));

        SteamOwnedGamesRoot? root;
        try
        {
            root = JsonSerializer.Deserialize<SteamOwnedGamesRoot>(body, Options);
        }
        catch (JsonException exception)
        {
            throw new SteamApiException(
                $"Steam returned a response that could not be parsed for '{account.Name}'.",
                exception);
        }

        var payload = root?.Response;

        // {"response":{}} â€” Steam's answer for a private or non-existent profile.
        if (payload?.Games is null)
        {
            return GameFetchResult.WithWarning(
                [],
                $"'{account.Name}' returned no game list. The profile is probably private, " +
                "or the Steam id is wrong.");
        }

        var games = payload.Games
            .Where(g => !string.IsNullOrWhiteSpace(g.Name))
            .Select(g => new Game(g.Name, g.AppId.ToString(CultureInfo.InvariantCulture)))
            .ToArray();

        return GameFetchResult.Ok(games);
    }

    private string BuildUrl(string steamId)
    {
        // Built by hand: v2.1 pulled in Microsoft.AspNetCore.WebUtilities for this alone.
        var query = string.Join('&',
        [
            $"key={Uri.EscapeDataString(_apiKey)}",
            $"steamid={Uri.EscapeDataString(steamId)}",
            "include_appinfo=1",
            "include_played_free_games=1",
        ]);

        return $"{BaseUrl}?{query}";
    }

    private static string BuildHttpError(HttpStatusCode status, string body)
    {
        var reason = status switch
        {
            HttpStatusCode.Forbidden => "Steam rejected the request - the API key is most likely wrong or expired.",
            HttpStatusCode.TooManyRequests => "Steam is rate limiting. Wait a little and try again.",
            _ => "Steam returned an error.",
        };

        var detail = string.IsNullOrWhiteSpace(body) ? "(no detail)" : body.Trim();
        if (detail.Length > 300) detail = detail[..300] + "...";

        return $"{reason} (HTTP {(int)status}) {detail}";
    }
}
```

- [ ] **Step 7: Verify and commit**

Run: `dotnet test --filter FullyQualifiedName~Steam` â†’ PASS (12).

```bash
git add src/GameLister.Sources.Steam tests/GameLister.Tests
git commit -m "feat: add Steam game source with honest errors and private-profile warning"
```

---

### Task 3: Fetch orchestration

Runs every source concurrently, collects per-account outcomes, and saves **once**.

**Files:**
- Create: `src/GameLister.App/FetchService.cs`
- Test: `tests/GameLister.Tests/App/FetchServiceTests.cs`

**Interfaces:**
- Consumes: `IGameSource`, `LibrarySession`, `Library`.
- Produces: `record FetchOutcome(Account Account, int Added, int Total, string? Warning, string? Error)` and `FetchService.FetchAllAsync(LibrarySession, IReadOnlyList<IGameSource>, IProgress<Account>?, CancellationToken) : Task<IReadOnlyList<FetchOutcome>>`.

- [ ] **Step 1: Write the failing tests**

```csharp
using GameLister.App;
using GameLister.Core.Model;
using GameLister.Core.Sources;
using GameLister.Core.Storage;

namespace GameLister.Tests.App;

public sealed class FetchServiceTests : IDisposable
{
    private readonly string _directory =
        Directory.CreateTempSubdirectory("gamelister-fetch").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private LibrarySession NewSession()
        => new(new JsonLibraryStore(Path.Combine(_directory, "library.json")));

    private sealed class FakeSource(Platform platform, Func<Account, GameFetchResult> handler)
        : IGameSource
    {
        public Platform Platform => platform;

        public Task<GameFetchResult> FetchOwnedGamesAsync(Account account, CancellationToken ct)
            => Task.FromResult(handler(account));
    }

    private static LibrarySession WithSteamAccount(LibrarySession session, string id, string name)
    {
        var updated = session.Current.WithAccount(new Account(Platform.Steam, id, name)).Value;
        session.ReplaceAll(updated);
        return session;
    }

    [Fact]
    public async Task FetchAll_AddsGamesToMatchingAccount()
    {
        var session = WithSteamAccount(NewSession(), "76561190000000001", "tester");

        var source = new FakeSource(Platform.Steam,
            _ => GameFetchResult.Ok([new Game("Terraria", "100001")]));

        var outcomes = await FetchService.FetchAllAsync(
            session, [source], null, CancellationToken.None);

        Assert.Single(outcomes);
        Assert.Equal(1, outcomes[0].Added);
        Assert.Equal(1, session.TotalGames);
    }

    [Fact]
    public async Task FetchAll_IsIdempotent()
    {
        var session = WithSteamAccount(NewSession(), "76561190000000001", "tester");
        var source = new FakeSource(Platform.Steam,
            _ => GameFetchResult.Ok([new Game("Terraria", "100001")]));

        await FetchService.FetchAllAsync(session, [source], null, CancellationToken.None);
        var second = await FetchService.FetchAllAsync(session, [source], null, CancellationToken.None);

        Assert.Equal(0, second[0].Added);
        Assert.Equal(1, session.TotalGames);
    }

    [Fact]
    public async Task FetchAll_SurfacesWarnings()
    {
        var session = WithSteamAccount(NewSession(), "76561190000000001", "tester");
        var source = new FakeSource(Platform.Steam,
            _ => GameFetchResult.WithWarning([], "profile is private"));

        var outcomes = await FetchService.FetchAllAsync(
            session, [source], null, CancellationToken.None);

        Assert.Equal("profile is private", outcomes[0].Warning);
    }

    [Fact]
    public async Task FetchAll_OneAccountFailing_DoesNotAbortTheOthers()
    {
        var session = NewSession();
        var library = session.Current
            .WithAccount(new Account(Platform.Steam, "76561190000000001", "good")).Value
            .WithAccount(new Account(Platform.Steam, "76561190000000002", "bad")).Value;
        session.ReplaceAll(library);

        var source = new FakeSource(Platform.Steam, account =>
            account.Name == "bad"
                ? throw new GameSourceException("boom")
                : GameFetchResult.Ok([new Game("Terraria", "100001")]));

        var outcomes = await FetchService.FetchAllAsync(
            session, [source], null, CancellationToken.None);

        Assert.Equal(2, outcomes.Count);
        Assert.Contains(outcomes, o => o.Error == "boom");
        Assert.Contains(outcomes, o => o.Added == 1);
        Assert.Equal(1, session.TotalGames);
    }

    [Fact]
    public async Task FetchAll_IgnoresAccountsWithNoMatchingSource()
    {
        var session = NewSession();
        session.AddManualAccount("shelf");

        var outcomes = await FetchService.FetchAllAsync(
            session, [], null, CancellationToken.None);

        Assert.Empty(outcomes);
    }

    [Fact]
    public async Task FetchAll_ReportsProgressPerAccount()
    {
        var session = WithSteamAccount(NewSession(), "76561190000000001", "tester");
        var source = new FakeSource(Platform.Steam, _ => GameFetchResult.Ok([]));

        var seen = new List<Account>();
        var progress = new Progress<Account>(seen.Add);

        await FetchService.FetchAllAsync(session, [source], progress, CancellationToken.None);

        // Progress<T> posts asynchronously; give the sync context a beat.
        await Task.Delay(50);
        Assert.Single(seen);
    }
}
```

- [ ] **Step 2: Add `ReplaceAll` to `LibrarySession`**

Tests and the fetch service both need to install a wholly rebuilt library.

```csharp
/// <summary>Replaces the whole library and persists it. Used by bulk operations.</summary>
public Result ReplaceAll(Library library)
{
    ArgumentNullException.ThrowIfNull(library);

    Current = library;
    _store.Save(Current);

    return Result.Success();
}
```

- [ ] **Step 3: Run to verify tests fail**

Run: `dotnet test --filter FullyQualifiedName~FetchServiceTests` â†’ FAIL, `FetchService` missing.

- [ ] **Step 4: Implement**

```csharp
using GameLister.Core.Model;
using GameLister.Core.Sources;

namespace GameLister.App;

public sealed record FetchOutcome(
    Account Account,
    int Added,
    int Total,
    string? Warning,
    string? Error);

/// <summary>
/// Fetches every account that has a matching source, concurrently, then saves once.
/// </summary>
/// <remarks>
/// v2.1 called SaveGame per game, and each call read, deserialized, serialized and
/// rewrote the entire library â€” 236 full file rewrites for one refresh. It also ran the
/// fetch from an <c>async void</c> command, so the prompt reprinted while HTTP was still
/// in flight. Here the whole run is awaited and the library is written exactly once.
/// </remarks>
public static class FetchService
{
    public static async Task<IReadOnlyList<FetchOutcome>> FetchAllAsync(
        LibrarySession session,
        IReadOnlyList<IGameSource> sources,
        IProgress<Account>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(sources);

        var work = session.Current.Accounts
            .Select(a => (Account: a.Account,
                          Source: sources.FirstOrDefault(s => s.Platform == a.Account.Platform)))
            .Where(pair => pair.Source is not null)
            .ToArray();

        if (work.Length == 0) return [];

        var results = await Task.WhenAll(work.Select(async pair =>
        {
            try
            {
                var fetched = await pair.Source!
                    .FetchOwnedGamesAsync(pair.Account, cancellationToken)
                    .ConfigureAwait(false);

                progress?.Report(pair.Account);
                return (pair.Account, Fetched: fetched, Error: (string?)null);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // One account's failure must not abort the rest of the run.
                progress?.Report(pair.Account);
                return (pair.Account, Fetched: (GameFetchResult?)null, Error: exception.Message);
            }
        })).ConfigureAwait(false);

        var library = session.Current;
        var outcomes = new List<FetchOutcome>();

        foreach (var (account, fetched, error) in results)
        {
            var existing = library.Find(account.Platform, account.Id);
            var before = existing?.Games.Count ?? 0;

            if (error is not null || fetched is null)
            {
                outcomes.Add(new FetchOutcome(account, 0, before, null, error));
                continue;
            }

            var merged = (existing?.Games ?? [])
                .UnionBy(fetched.Games, g => g.PlatformId ?? g.Name.ToLowerInvariant())
                .ToArray();

            var updated = library.WithGames(account.Platform, account.Id, merged);
            if (updated.IsSuccess) library = updated.Value;

            outcomes.Add(new FetchOutcome(
                account, merged.Length - before, merged.Length, fetched.Warning, null));
        }

        // One write for the whole run.
        session.ReplaceAll(library);

        return outcomes;
    }
}
```

- [ ] **Step 5: Verify and commit**

Run: `dotnet test --filter FullyQualifiedName~FetchServiceTests` â†’ PASS (6).

```bash
git add src/GameLister.App tests/GameLister.Tests/App/FetchServiceTests.cs
git commit -m "feat: add concurrent fetch orchestration with a single save"
```

---

### Task 4: Wire into the TUI

**Files:**
- Create: `src/GameLister.App/Screens/SettingsScreen.cs`
- Create: `src/GameLister.App/Screens/FetchScreen.cs`
- Modify: `src/GameLister.App/Screens/AccountsScreen.cs` (add Steam account)
- Modify: `src/GameLister.App/AppShell.cs` (menu entries, source construction)
- Modify: `src/GameLister.App/Program.cs` (HttpClient + secret store wiring)

**Interfaces:**
- Consumes: `FetchService`, `SteamGameSource`, `SteamId`, `ISecretStore`, `AppSecrets`.
- Produces: menu entries "Fetch / refresh games" and "Settings"; `AppShell` now takes `ISecretStore` and an `HttpClient`.

- [ ] **Step 1: Implement `SettingsScreen`**

```csharp
using GameLister.Core.Secrets;
using Spectre.Console;

namespace GameLister.App.Screens;

public sealed class SettingsScreen(IAnsiConsole console, ISecretStore secrets)
{
    public Task RunAsync()
    {
        var current = secrets.Load();

        console.WriteLine();
        console.MarkupLine(current.SteamApiKey is null
            ? "[yellow]No Steam API key saved.[/]"
            : "[green]Steam API key is saved.[/] [grey](stored encrypted)[/]");
        console.MarkupLine("[grey]Get one free at https://steamcommunity.com/dev/apikey[/]");
        console.WriteLine();

        var key = console.Prompt(
            new TextPrompt<string>("Steam API key [grey](empty to leave unchanged)[/]:")
                .AllowEmpty()
                .Secret());

        if (string.IsNullOrWhiteSpace(key)) return Task.CompletedTask;

        secrets.Save(current with { SteamApiKey = key.Trim() });
        console.MarkupLine("[green]Saved.[/]");

        return Task.CompletedTask;
    }
}
```

- [ ] **Step 2: Implement `FetchScreen`**

```csharp
using GameLister.Core.Model;
using GameLister.Core.Sources;
using Spectre.Console;

namespace GameLister.App.Screens;

public sealed class FetchScreen(
    IAnsiConsole console,
    LibrarySession session,
    IReadOnlyList<IGameSource> sources)
{
    public async Task RunAsync()
    {
        if (sources.Count == 0)
        {
            console.MarkupLine(
                "[yellow]No sources are configured.[/] " +
                "[grey]Add a Steam API key under Settings first.[/]");
            return;
        }

        var fetchable = session.Current.Accounts
            .Count(a => sources.Any(s => s.Platform == a.Account.Platform));

        if (fetchable == 0)
        {
            console.MarkupLine("[yellow]No accounts to fetch for.[/]");
            return;
        }

        IReadOnlyList<FetchOutcome> outcomes = [];

        await console.Status()
            .Spinner(Spinner.Known.Dots)
            .StartAsync($"Fetching {fetchable} account(s)...", async ctx =>
            {
                var done = 0;
                var progress = new Progress<Account>(account =>
                {
                    done++;
                    ctx.Status($"Fetched {done}/{fetchable} - {Markup.Escape(account.Name)}");
                });

                outcomes = await FetchService.FetchAllAsync(
                    session, sources, progress, CancellationToken.None);
            });

        Report(outcomes);
    }

    private void Report(IReadOnlyList<FetchOutcome> outcomes)
    {
        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderColor(Color.Grey)
            .AddColumn("Account")
            .AddColumn("Platform")
            .AddColumn(new TableColumn("Added").RightAligned())
            .AddColumn(new TableColumn("Total").RightAligned())
            .AddColumn("Result");

        foreach (var outcome in outcomes)
        {
            var status = outcome.Error is not null
                ? $"[red]{Markup.Escape(outcome.Error)}[/]"
                : outcome.Warning is not null
                    ? $"[yellow]{Markup.Escape(outcome.Warning)}[/]"
                    : "[green]ok[/]";

            table.AddRow(
                Markup.Escape(outcome.Account.Name),
                outcome.Account.Platform.ToString(),
                outcome.Added.ToString(System.Globalization.CultureInfo.InvariantCulture),
                outcome.Total.ToString(System.Globalization.CultureInfo.InvariantCulture),
                status);
        }

        console.Write(table);
    }
}
```

- [ ] **Step 3: Add Steam account creation to `AccountsScreen`**

Add a menu constant `AddSteam = "Add a Steam account"` and this method, wired into the switch:

```csharp
private void AddSteamAccount()
{
    var name = console.Prompt(new TextPrompt<string>("Steam account name:").AllowEmpty());
    if (string.IsNullOrWhiteSpace(name)) return;

    var id = console.Prompt(new TextPrompt<string>("SteamID64 [grey](17 digits)[/]:")
        .AllowEmpty()
        .Validate(value => SteamId.IsValid(value)
            ? ValidationResult.Success()
            : ValidationResult.Error("[red]A SteamID64 is exactly 17 digits.[/]")));

    if (string.IsNullOrWhiteSpace(id)) return;

    Report(
        session.AddAccount(Platform.Steam, id.Trim(), name.Trim()),
        $"Added Steam account '{name.Trim()}'.");
}
```

Add the matching `AddAccount` to `LibrarySession`:

```csharp
public Result AddAccount(Platform platform, string id, string name)
{
    if (string.IsNullOrWhiteSpace(id)) return Result.Failure("Account id must not be empty.");
    if (string.IsNullOrWhiteSpace(name)) return Result.Failure("Account name must not be empty.");

    return Commit(Current.WithAccount(new Account(platform, id.Trim(), name.Trim())));
}
```

Also delete the "fetching is not wired up yet" notice â€” it is now false.

- [ ] **Step 4: Wire `AppShell` and `Program`**

`AppShell` gains constructor parameters `ISecretStore secrets` and `Func<IReadOnlyList<IGameSource>> sourceFactory`, two menu entries, and two switch arms. The factory is re-evaluated per fetch so that saving a key in Settings takes effect without restarting.

`Program.cs`:

```csharp
using GameLister.App;
using GameLister.Core.Secrets;
using GameLister.Core.Sources;
using GameLister.Core.Storage;
using GameLister.Sources.Steam;
using Spectre.Console;

var options = AppOptions.Parse(args);

try
{
    var session = new LibrarySession(new JsonLibraryStore());
    var secrets = new DpapiSecretStore();

    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };

    IReadOnlyList<IGameSource> BuildSources()
    {
        var key = secrets.Load().SteamApiKey;
        return string.IsNullOrWhiteSpace(key) ? [] : [new SteamGameSource(http, key)];
    }

    AnsiConsole.Write(new FigletText("GameLister").Color(Color.SteelBlue));
    FirstRunImport.Offer(AnsiConsole.Console, session, AppPaths.BaseDirectory);

    await new AppShell(AnsiConsole.Console, session, secrets, BuildSources, options).RunAsync();

    return 0;
}
catch (Exception exception)
{
    AnsiConsole.MarkupLine($"[red]{Markup.Escape(exception.Message)}[/]");
    if (options.Verbose) AnsiConsole.WriteException(exception);
    return 1;
}
```

- [ ] **Step 5: Update `AppShellTests` for the new signature and menu order**

Menu becomes: Search, Accounts, Fetch, Import, Settings, Quit. Update the index constants in existing tests and add:

```csharp
[Fact]
public async Task Shell_FetchWithNoApiKey_ExplainsRatherThanFailing()
{
    var console = NewConsole();
    SelectMenuItem(console, 2);   // Fetch
    SelectMenuItem(console, 5);   // Quit

    await new AppShell(console, NewSession(), new InMemorySecretStore(),
        () => [], new AppOptions(false)).RunAsync();

    Assert.Contains("No sources are configured", console.Output, StringComparison.Ordinal);
}
```

with a test double:

```csharp
internal sealed class InMemorySecretStore : ISecretStore
{
    private AppSecrets _secrets = AppSecrets.Empty;

    public AppSecrets Load() => _secrets;

    public void Save(AppSecrets secrets) => _secrets = secrets;
}
```

`InMemorySecretStore` also removes the DPAPI dependency from shell tests, so they would run on non-Windows CI.

- [ ] **Step 6: Verify and commit**

Run: `dotnet build` â†’ 0 warnings. `dotnet test` â†’ all pass.

```bash
git add src tests
git commit -m "feat: wire Steam fetch, settings and Steam accounts into the TUI"
```

---

### Task 5: Real fetch against the live accounts

- [ ] **Step 1: Republish the tryout build**

```powershell
$out = Join-Path $env:TEMP "gamelister-tryout"
dotnet publish src/GameLister.App -c Release -o $out
```

If publish fails with a file lock, the previous instance is still running â€” close it first.

- [ ] **Step 2: Run and fetch**

Manual acceptance checklist:
- Settings accepts the Steam API key; input is masked and `secrets.dat` contains no plaintext.
- Fetch shows a spinner with per-account progress, not a frozen screen.
- The summary table lists all 5 accounts with added/total counts.
- Re-running fetch immediately reports `Added: 0` everywhere â€” proving idempotency against live data.
- Total stays at or above 236; the count only grows if games were bought since 2026-04-20.
- Deliberately break one account's id to confirm the run continues and reports that one account as failed.

- [ ] **Step 3: Confirm a single write**

The library's modified timestamp should update exactly once per fetch, not once per game.

---

## Definition of done

- All five real Steam accounts refresh in one run, concurrently, with visible progress.
- A private profile or bad key produces a message naming the actual cause.
- One account failing does not stop the others.
- The library is written once per fetch.
- Full suite green, zero warnings.

## Not in this plan

- **Epic OAuth** (spec phase 5).
- **Deleting `GameLister/` and `SteamAPIHandler/`** â€” done in phase 5 once nothing references the old tree.
- **Release packaging and history purge** (spec phase 6).
