# GameLister Epic Source Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add Epic Games accounts whose owned-games list is fetched automatically, using the same OAuth flow the Epic launcher itself uses.

**Architecture:** A `GameLister.Sources.Epic` project, quarantined so that when Epic changes an endpoint exactly one assembly is affected. Auth (interactive, one-time) is separate from fetching (non-interactive, repeatable): `EpicAuthClient` exchanges and refreshes tokens, `EpicLibraryClient` pages entitlements and resolves names, and `EpicGameSource` implements `IGameSource` using stored tokens.

**Tech Stack:** .NET 10, System.Text.Json, xUnit.

**Spec:** `docs/superpowers/specs/2026-08-12-gamelister-redesign-design.md` (phase 5)
**Depends on:** foundation, TUI and Steam plans, all complete (129 tests green).

## Outcome — verified live on 2026-08-12

**Epic integration works.** Confirmed against a real Epic account: 95 games fetched into
the unified library alongside 5 Steam accounts, and a repeat fetch reported `Added: 0` for
every account.

What the live run proved, beyond what the fixtures could:

- The token endpoint, the launcher client id and secret, and the Basic-auth request format
  are all correct as written in `EpicEndpoints`.
- The library service host, cursor paging, and the catalog bulk lookup all behave as the
  fixtures assumed. **No DTO or endpoint needed correcting** — the community-documented
  shapes were accurate.
- Category filtering produced a plausible count rather than an inflated one, so DLC and
  Unreal Engine assets are being excluded as intended.

One real defect surfaced only in live use, and it is recorded because it is the useful
part of this story: the first attempt failed with Epic's *"authorization code was not
found"*. The cause was not Epic — it was this plan asking the user to select one value out
of an unbroken line of JSON, which is error-prone by construction. Fixed by extracting the
code from whatever is pasted (JSON blob, redirect URL, or bare code) and validating it
before any network call. The lesson generalises: the integration was sound, and the
interaction design around it was not.

The confidence statement below is preserved as written *before* implementation, because
what it got right and wrong is worth keeping.

---

## Confidence statement — written before implementing

Everything in the previous four plans was verifiable by compiling and testing. **This one is not.**

- The flow's *shape* is well established: it is what the open-source Legendary client does, and the launcher's client credentials are public knowledge.
- The exact live request and response formats are **unverified**. Epic does not document them and they change without notice.
- Therefore: every unit test here runs against **recorded fixtures that I authored from the documented-by-community shapes**, not against captured live traffic. They prove the parsing and orchestration logic. They do **not** prove the shapes are currently correct.
- **The first successful live fetch is the actual proof.** A `--diagnose` flag dumps raw responses so a shape mismatch is diagnosable in one run rather than guessed at.
- If a shape turns out to be wrong, the fix is a DTO change plus a corrected fixture. The orchestration, storage and UI above it do not change.

Do not let the green test suite in this plan be mistaken for evidence that Epic integration works. It is evidence that our code does what we believe Epic returns.

## Global Constraints

All prior constraints hold. Additionally:

- `GameLister.Sources.Epic` is referenced **only** by `GameLister.App`. Nothing in Core or Steam may reference it.
- Epic refresh tokens are account credentials. They are stored only via `ISecretStore` (DPAPI-encrypted) and must never be logged, printed, or written to `library.json` — including under `--diagnose`, which redacts them.
- Tokens are per Epic account, keyed by Epic account id. One user may add several Epic accounts.
- Expired access tokens refresh silently. An expired *refresh* token produces a clear "log in again" message, never a crash or a stack trace.
- Fixtures contain fake account ids, fake tokens and fake catalog ids.

---

### Task 1: Per-account Epic token storage

`AppSecrets` currently holds a single `EpicTokens`. Several Epic accounts each need their own.

**Files:**
- Modify: `src/GameLister.Core/Secrets/AppSecrets.cs`
- Modify: `tests/GameLister.Tests/Secrets/DpapiSecretStoreTests.cs`

**Interfaces:**
- Produces: `AppSecrets(string? SteamApiKey, IReadOnlyDictionary<string, EpicTokens>? EpicAccounts)` plus helpers `EpicFor(string accountId) : EpicTokens?` and `WithEpic(string accountId, EpicTokens) : AppSecrets`.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact]
public void WithEpic_AddsTokensForAnAccount()
{
    var tokens = new EpicTokens("a", "r", DateTimeOffset.UtcNow.AddHours(8));
    var secrets = AppSecrets.Empty.WithEpic("acct-1", tokens);

    Assert.Equal("a", secrets.EpicFor("acct-1")!.AccessToken);
    Assert.Null(secrets.EpicFor("acct-2"));
}

[Fact]
public void WithEpic_ReplacesTokensForTheSameAccount()
{
    var secrets = AppSecrets.Empty
        .WithEpic("acct-1", new EpicTokens("old", "r", DateTimeOffset.UtcNow))
        .WithEpic("acct-1", new EpicTokens("new", "r", DateTimeOffset.UtcNow));

    Assert.Single(secrets.EpicAccounts!);
    Assert.Equal("new", secrets.EpicFor("acct-1")!.AccessToken);
}

[Fact]
public void SaveThenLoad_RoundTripsMultipleEpicAccounts()
{
    var store = new DpapiSecretStore(SecretsPath);
    store.Save(AppSecrets.Empty
        .WithEpic("acct-1", new EpicTokens("a1", "r1", DateTimeOffset.UtcNow.AddHours(8)))
        .WithEpic("acct-2", new EpicTokens("a2", "r2", DateTimeOffset.UtcNow.AddHours(8))));

    var loaded = store.Load();

    Assert.Equal("a1", loaded.EpicFor("acct-1")!.AccessToken);
    Assert.Equal("a2", loaded.EpicFor("acct-2")!.AccessToken);
}

[Fact]
public void SavedFile_DoesNotContainRefreshTokenInPlaintext()
{
    var store = new DpapiSecretStore(SecretsPath);
    store.Save(AppSecrets.Empty.WithEpic(
        "acct-1", new EpicTokens("access", "SECRETREFRESHTOKEN", DateTimeOffset.UtcNow)));

    var asText = System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(SecretsPath));

    Assert.DoesNotContain("SECRETREFRESHTOKEN", asText, StringComparison.Ordinal);
}
```

Replace the existing `SaveThenLoad_RoundTripsEpicTokens` test, which used the old single-token shape.

- [ ] **Step 2: Implement**

```csharp
namespace GameLister.Core.Secrets;

/// <summary>
/// Epic OAuth tokens for one account. The refresh token grants access to the account,
/// so this is only ever persisted through an <see cref="ISecretStore"/>.
/// </summary>
public sealed record EpicTokens(string AccessToken, string RefreshToken, DateTimeOffset ExpiresAt)
{
    /// <summary>Treats near-expiry as expired, so a fetch does not race the clock.</summary>
    public bool IsExpired => DateTimeOffset.UtcNow >= ExpiresAt - TimeSpan.FromMinutes(2);
}

public sealed record AppSecrets(
    string? SteamApiKey,
    IReadOnlyDictionary<string, EpicTokens>? EpicAccounts)
{
    public static AppSecrets Empty { get; } = new(null, null);

    public EpicTokens? EpicFor(string accountId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accountId);

        return EpicAccounts is not null && EpicAccounts.TryGetValue(accountId, out var tokens)
            ? tokens
            : null;
    }

    public AppSecrets WithEpic(string accountId, EpicTokens tokens)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accountId);
        ArgumentNullException.ThrowIfNull(tokens);

        var updated = EpicAccounts is null
            ? new Dictionary<string, EpicTokens>(StringComparer.Ordinal)
            : new Dictionary<string, EpicTokens>(EpicAccounts, StringComparer.Ordinal);

        updated[accountId] = tokens;

        return this with { EpicAccounts = updated };
    }

    public AppSecrets WithoutEpic(string accountId)
    {
        if (EpicAccounts is null) return this;

        var updated = new Dictionary<string, EpicTokens>(EpicAccounts, StringComparer.Ordinal);
        updated.Remove(accountId);

        return this with { EpicAccounts = updated };
    }
}
```

- [ ] **Step 3: Fix compilation fallout**

`LibrarySession.ImportFrom` constructs `existing with { SteamApiKey = ... }` — unaffected. `SettingsScreen` likewise. Search for any other use of the removed `Epic` property and update.

- [ ] **Step 4: Verify and commit**

Run: `dotnet test` → all pass.

```bash
git add src/GameLister.Core/Secrets tests/GameLister.Tests/Secrets
git commit -m "feat: store Epic tokens per account"
```

---

### Task 2: Epic auth client

**Files:**
- Create: `src/GameLister.Sources.Epic/GameLister.Sources.Epic.csproj`
- Create: `src/GameLister.Sources.Epic/EpicEndpoints.cs`
- Create: `src/GameLister.Sources.Epic/EpicAuthException.cs`
- Create: `src/GameLister.Sources.Epic/EpicAuthClient.cs`
- Create: `src/GameLister.Sources.Epic/EpicDtos.cs`
- Test: `tests/GameLister.Tests/Sources/EpicAuthClientTests.cs`
- Fixtures: `epic-token.json`, `epic-token-error.json`

**Interfaces:**
- Produces:
  - `EpicEndpoints` — the URLs and public launcher client credentials, in one place so a breaking change has one address.
  - `record EpicSession(string AccountId, string DisplayName, EpicTokens Tokens)`
  - `EpicAuthClient(HttpClient)` with `ExchangeAuthorizationCodeAsync(string code, CancellationToken) : Task<EpicSession>`, `RefreshAsync(EpicTokens, CancellationToken) : Task<EpicSession>`, and `static string LoginUrl`, `static string RedirectUrl`.

- [ ] **Step 1: Create the project**

```bash
dotnet new classlib -o src/GameLister.Sources.Epic -n GameLister.Sources.Epic
rm src/GameLister.Sources.Epic/Class1.cs
dotnet sln add src/GameLister.Sources.Epic/GameLister.Sources.Epic.csproj
dotnet add src/GameLister.Sources.Epic/GameLister.Sources.Epic.csproj reference src/GameLister.Core/GameLister.Core.csproj
dotnet add src/GameLister.App/GameLister.App.csproj reference src/GameLister.Sources.Epic/GameLister.Sources.Epic.csproj
dotnet add tests/GameLister.Tests/GameLister.Tests.csproj reference src/GameLister.Sources.Epic/GameLister.Sources.Epic.csproj
```

- [ ] **Step 2: Create fixtures**

`epic-token.json` — fake everything:

```json
{
  "access_token": "FAKE_ACCESS_TOKEN",
  "expires_in": 28800,
  "expires_at": "2026-08-13T04:00:00.000Z",
  "token_type": "bearer",
  "refresh_token": "FAKE_REFRESH_TOKEN",
  "refresh_expires": 1987200,
  "refresh_expires_at": "2026-09-03T20:00:00.000Z",
  "account_id": "fake0account0id0000000000000000",
  "client_id": "34a02cf8f4414e29b15921876da36f9a",
  "displayName": "fake_display_name"
}
```

`epic-token-error.json`:

```json
{
  "errorCode": "errors.com.epicgames.account.oauth.authorization_code_not_found",
  "errorMessage": "Sorry the authorization code you supplied was not found. It is possible that it was no longer valid",
  "numericErrorCode": 18059
}
```

- [ ] **Step 3: Write the failing tests**

```csharp
using System.Net;
using GameLister.Sources.Epic;

namespace GameLister.Tests.Sources;

public class EpicAuthClientTests
{
    private static EpicAuthClient Client(StubHttpMessageHandler handler)
        => new(new HttpClient(handler));

    [Fact]
    public void LoginUrl_PointsAtEpicWithTheLauncherClientId()
    {
        Assert.Contains("epicgames.com", EpicAuthClient.LoginUrl, StringComparison.Ordinal);
        Assert.Contains(EpicEndpoints.LauncherClientId, EpicAuthClient.LoginUrl, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Exchange_ReturnsSessionWithTokensAndIdentity()
    {
        var client = Client(StubHttpMessageHandler.FromFixture("epic-token.json"));

        var session = await client.ExchangeAuthorizationCodeAsync("CODE", CancellationToken.None);

        Assert.Equal("fake0account0id0000000000000000", session.AccountId);
        Assert.Equal("fake_display_name", session.DisplayName);
        Assert.Equal("FAKE_ACCESS_TOKEN", session.Tokens.AccessToken);
        Assert.Equal("FAKE_REFRESH_TOKEN", session.Tokens.RefreshToken);
        Assert.False(session.Tokens.IsExpired);
    }

    [Fact]
    public async Task Exchange_SendsBasicAuthAndAuthorizationCodeGrant()
    {
        var handler = StubHttpMessageHandler.FromFixture("epic-token.json");

        await Client(handler).ExchangeAuthorizationCodeAsync("MYCODE", CancellationToken.None);

        Assert.Equal("Basic", handler.LastRequestAuthScheme);
        Assert.Contains("grant_type=authorization_code", handler.LastRequestBody!, StringComparison.Ordinal);
        Assert.Contains("code=MYCODE", handler.LastRequestBody!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Exchange_BadCode_ThrowsWithEpicsOwnMessage()
    {
        var handler = new StubHttpMessageHandler(
            HttpStatusCode.BadRequest,
            File.ReadAllText(Path.Combine("Fixtures", "epic-token-error.json")));

        var exception = await Assert.ThrowsAsync<EpicAuthException>(
            () => Client(handler).ExchangeAuthorizationCodeAsync("BAD", CancellationToken.None));

        Assert.Contains("no longer valid", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Refresh_SendsRefreshTokenGrant()
    {
        var handler = StubHttpMessageHandler.FromFixture("epic-token.json");
        var expired = new EpicTokens("old", "MYREFRESH", DateTimeOffset.UtcNow.AddHours(-1));

        await Client(handler).RefreshAsync(expired, CancellationToken.None);

        Assert.Contains("grant_type=refresh_token", handler.LastRequestBody!, StringComparison.Ordinal);
        Assert.Contains("refresh_token=MYREFRESH", handler.LastRequestBody!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Refresh_Rejected_SaysToLogInAgain()
    {
        var handler = new StubHttpMessageHandler(
            HttpStatusCode.BadRequest,
            File.ReadAllText(Path.Combine("Fixtures", "epic-token-error.json")));

        var exception = await Assert.ThrowsAsync<EpicAuthException>(
            () => Client(handler).RefreshAsync(
                new EpicTokens("a", "r", DateTimeOffset.UtcNow), CancellationToken.None));

        Assert.Contains("log in", exception.Message, StringComparison.OrdinalIgnoreCase);
    }
}
```

`StubHttpMessageHandler` gains `LastRequestBody` and `LastRequestAuthScheme` so these are assertable.

- [ ] **Step 4: Implement**

`EpicEndpoints.cs`:

```csharp
namespace GameLister.Sources.Epic;

/// <summary>
/// Every Epic URL and credential in one place.
/// </summary>
/// <remarks>
/// These are the Epic Games Launcher's own public client credentials, the same ones the
/// open-source Legendary client uses. None of this is documented or supported by Epic;
/// when Epic changes it, this file is the single address to fix.
/// </remarks>
public static class EpicEndpoints
{
    public const string LauncherClientId = "34a02cf8f4414e29b15921876da36f9a";
    public const string LauncherClientSecret = "daafbccc737745039dffe53d94fc76cf";

    public const string TokenUrl =
        "https://account-public-service-prod03.ol.epicgames.com/account/api/oauth/token";

    public const string LibraryItemsUrl =
        "https://library-service.live.use1a.on.epicgames.com/library/api/public/items";

    public const string CatalogBulkUrl =
        "https://catalog-public-service-prod06.ol.epicgames.com/catalog/api/shared/bulk/items";

    public const string RedirectUrl =
        $"https://www.epicgames.com/id/api/redirect?clientId={LauncherClientId}&responseType=code";
}
```

`EpicAuthClient.cs` — the essentials:

```csharp
public sealed record EpicSession(string AccountId, string DisplayName, EpicTokens Tokens);

public sealed class EpicAuthClient(HttpClient client)
{
    public static string LoginUrl =>
        "https://www.epicgames.com/id/login?redirectUrl=" +
        Uri.EscapeDataString(EpicEndpoints.RedirectUrl);

    public static string RedirectUrl => EpicEndpoints.RedirectUrl;

    public Task<EpicSession> ExchangeAuthorizationCodeAsync(string code, CancellationToken ct)
        => PostTokenAsync(
            new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["token_type"] = "eg1",
            },
            "The authorization code was rejected. Codes are single-use and expire quickly - " +
            "start the login again and paste a fresh one.",
            ct);

    public Task<EpicSession> RefreshAsync(EpicTokens tokens, CancellationToken ct)
        => PostTokenAsync(
            new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["refresh_token"] = tokens.RefreshToken,
                ["token_type"] = "eg1",
            },
            "The saved Epic login has expired. Please log in again.",
            ct);

    private async Task<EpicSession> PostTokenAsync(
        Dictionary<string, string> form, string failureHint, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, EpicEndpoints.TokenUrl)
        {
            Content = new FormUrlEncodedContent(form),
        };

        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes(
            $"{EpicEndpoints.LauncherClientId}:{EpicEndpoints.LauncherClientSecret}"));

        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);

        using var response = await client.SendAsync(request, ct).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
            throw new EpicAuthException($"{failureHint} {DescribeError(body)}");

        var token = Deserialize<EpicTokenResponse>(body);

        if (string.IsNullOrWhiteSpace(token?.AccessToken)
            || string.IsNullOrWhiteSpace(token.RefreshToken)
            || string.IsNullOrWhiteSpace(token.AccountId))
        {
            throw new EpicAuthException(
                "Epic returned a token response missing required fields. " +
                "The endpoint has most likely changed - run with --diagnose to see it.");
        }

        return new EpicSession(
            token.AccountId,
            string.IsNullOrWhiteSpace(token.DisplayName) ? token.AccountId : token.DisplayName,
            new EpicTokens(
                token.AccessToken,
                token.RefreshToken,
                DateTimeOffset.UtcNow.AddSeconds(token.ExpiresIn > 0 ? token.ExpiresIn : 3600)));
    }
}
```

`DescribeError` parses `errorMessage` out of Epic's error body and falls back to a truncated raw body. **It must never echo the request form**, which contains the refresh token.

- [ ] **Step 5: Verify and commit**

Run: `dotnet test --filter FullyQualifiedName~EpicAuth` → PASS (6).

```bash
git commit -m "feat: add Epic OAuth token exchange and refresh"
```

---

### Task 3: Epic library client

Two calls: page the entitlements, then bulk-resolve names and filter to games.

**Files:**
- Create: `src/GameLister.Sources.Epic/EpicLibraryClient.cs`
- Test: `tests/GameLister.Tests/Sources/EpicLibraryClientTests.cs`
- Fixtures: `epic-library-page1.json`, `epic-library-page2.json`, `epic-catalog-bulk.json`

**Interfaces:**
- Produces: `EpicLibraryClient(HttpClient)` with `GetOwnedGamesAsync(string accessToken, CancellationToken) : Task<IReadOnlyList<Game>>`.

- [ ] **Step 1: Create fixtures**

`epic-library-page1.json` — note the cursor, which drives paging:

```json
{
  "responseMetadata": { "nextCursor": "CURSOR2" },
  "records": [
    { "namespace": "ns1", "catalogItemId": "cat-game-1", "appName": "app1" },
    { "namespace": "ns2", "catalogItemId": "cat-dlc-1", "appName": "app2" }
  ]
}
```

`epic-library-page2.json` — no cursor, so paging stops:

```json
{
  "responseMetadata": {},
  "records": [
    { "namespace": "ns3", "catalogItemId": "cat-game-2", "appName": "app3" },
    { "namespace": "ns4", "catalogItemId": "cat-asset-1", "appName": "app4" }
  ]
}
```

`epic-catalog-bulk.json` — one entry per catalog id, categories deciding what is a game:

```json
{
  "cat-game-1": {
    "title": "Control",
    "categories": [{ "path": "games" }, { "path": "applications" }]
  },
  "cat-game-2": {
    "title": "Alan Wake 2",
    "categories": [{ "path": "games" }]
  },
  "cat-dlc-1": {
    "title": "Control - Expansion Pass",
    "categories": [{ "path": "games" }, { "path": "addons" }]
  },
  "cat-asset-1": {
    "title": "Some Unreal Engine Asset",
    "categories": [{ "path": "assets" }, { "path": "plugins" }]
  }
}
```

- [ ] **Step 2: Write the failing tests**

```csharp
[Fact]
public async Task GetOwnedGames_FollowsCursorAcrossPages()
{
    var handler = new SequencedHttpMessageHandler(
    [
        Fixture("epic-library-page1.json"),
        Fixture("epic-library-page2.json"),
        Fixture("epic-catalog-bulk.json"),
    ]);

    var games = await new EpicLibraryClient(new HttpClient(handler))
        .GetOwnedGamesAsync("TOKEN", CancellationToken.None);

    // 4 entitlements across 2 pages, of which 2 are games.
    Assert.Equal(2, games.Count);
}

[Fact]
public async Task GetOwnedGames_ResolvesTitlesFromCatalog()
{
    var games = await NewClient().GetOwnedGamesAsync("TOKEN", CancellationToken.None);

    Assert.Contains(games, g => g.Name == "Control");
    Assert.Contains(games, g => g.Name == "Alan Wake 2");
}

[Fact]
public async Task GetOwnedGames_ExcludesDlcAndEngineAssets()
{
    var games = await NewClient().GetOwnedGamesAsync("TOKEN", CancellationToken.None);

    Assert.DoesNotContain(games, g => g.Name.Contains("Expansion Pass", StringComparison.Ordinal));
    Assert.DoesNotContain(games, g => g.Name.Contains("Unreal Engine Asset", StringComparison.Ordinal));
}

[Fact]
public async Task GetOwnedGames_KeepsCatalogItemIdAsPlatformId()
{
    var games = await NewClient().GetOwnedGamesAsync("TOKEN", CancellationToken.None);

    Assert.Contains(games, g => g.PlatformId == "cat-game-1");
}

[Fact]
public async Task GetOwnedGames_SendsBearerToken()
{
    var handler = ...;
    await new EpicLibraryClient(new HttpClient(handler)).GetOwnedGamesAsync("TOKEN", CancellationToken.None);

    Assert.Equal("bearer", handler.LastRequestAuthScheme, ignoreCase: true);
}

[Fact]
public async Task GetOwnedGames_Unauthorized_ThrowsAuthException()
{
    var handler = new StubHttpMessageHandler(HttpStatusCode.Unauthorized, "{}");

    await Assert.ThrowsAsync<EpicAuthException>(
        () => new EpicLibraryClient(new HttpClient(handler))
            .GetOwnedGamesAsync("TOKEN", CancellationToken.None));
}

[Fact]
public async Task GetOwnedGames_StopsAfterPageLimit()
{
    // A cursor that never clears must not loop forever.
    var handler = new AlwaysCursorHandler();

    await new EpicLibraryClient(new HttpClient(handler))
        .GetOwnedGamesAsync("TOKEN", CancellationToken.None);

    Assert.True(handler.CallCount <= EpicLibraryClient.MaxPages + 1);
}
```

`SequencedHttpMessageHandler` returns queued responses in order.

- [ ] **Step 3: Implement**

Key points the implementation must honour:

- Page with `?cursor=` until `nextCursor` is absent, capped by `MaxPages = 50` so a misbehaving cursor cannot spin forever.
- Bulk-resolve catalog ids in **chunks of 50** — the endpoint takes repeated `id=` parameters and long URLs fail.
- A record whose catalog entry is missing is **skipped with no name invented**.
- Game test: categories contain `games` and contain neither `addons` nor `dlc`; entries whose only categories are `assets`/`plugins`/`engines` are excluded.
- 401 throws `EpicAuthException` so the caller knows to refresh or re-auth; other non-2xx throws `GameSourceException` with Epic's body.

- [ ] **Step 4: Verify and commit**

Run: `dotnet test --filter FullyQualifiedName~EpicLibrary` → PASS (7).

```bash
git commit -m "feat: add Epic library paging and catalog name resolution"
```

---

### Task 4: EpicGameSource

Ties tokens to fetching, refreshing silently when the access token has expired.

**Files:**
- Create: `src/GameLister.Sources.Epic/EpicGameSource.cs`
- Test: `tests/GameLister.Tests/Sources/EpicGameSourceTests.cs`

**Interfaces:**
- Produces: `EpicGameSource(EpicAuthClient auth, EpicLibraryClient library, ISecretStore secrets)` implementing `IGameSource` with `Platform => Platform.Epic`.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact]
public async Task Fetch_NoStoredTokens_TellsUserToAuthenticate()
{
    var source = new EpicGameSource(auth, library, new InMemorySecretStore());

    var exception = await Assert.ThrowsAsync<EpicAuthException>(
        () => source.FetchOwnedGamesAsync(EpicAccount("acct-1"), CancellationToken.None));

    Assert.Contains("not signed in", exception.Message, StringComparison.OrdinalIgnoreCase);
}

[Fact]
public async Task Fetch_ValidToken_DoesNotRefresh()
{
    // ... refresh call count stays 0
}

[Fact]
public async Task Fetch_ExpiredAccessToken_RefreshesAndPersistsNewTokens()
{
    // ... refresh called once, and the store now holds the new access token
}

[Fact]
public async Task Fetch_RefreshRejected_SaysToLogInAgain()
{
    // ... EpicAuthException mentioning logging in again
}

[Fact]
public async Task Fetch_ReturnsGamesFromLibraryClient()
{
    // ... games come back with catalogItemId as PlatformId
}
```

- [ ] **Step 2: Implement**

The refresh path must persist the refreshed tokens through `ISecretStore` immediately, or every run pays a refresh.

- [ ] **Step 3: Verify and commit**

```bash
git commit -m "feat: add Epic game source with silent token refresh"
```

---

### Task 5: TUI wiring

**Files:**
- Create: `src/GameLister.App/Screens/EpicLoginScreen.cs`
- Modify: `src/GameLister.App/Screens/AccountsScreen.cs` (add / re-authenticate Epic)
- Modify: `src/GameLister.App/Program.cs` (construct Epic source when tokens exist)
- Modify: `src/GameLister.App/AppOptions.cs` (add `--diagnose`)

- [ ] **Step 1: `--diagnose` flag**

Parsed exactly like `--verbose`. When set, the Epic clients log request URLs and raw response bodies, **with `Authorization` headers and any `refresh_token` / `access_token` values replaced by `***`**. Add a test asserting the redaction.

- [ ] **Step 2: `EpicLoginScreen`**

The interactive flow:

1. Explain plainly, once, that this uses the launcher's own unofficial login and may break when Epic changes it.
2. Open `EpicAuthClient.LoginUrl` in the default browser via `Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })`. If that fails, print the URL to copy manually — never a hard failure.
3. Tell the user to sign in, then open `EpicAuthClient.RedirectUrl`, and paste the `authorizationCode` value from the JSON shown.
4. Prompt for the code (masked).
5. Exchange, save tokens under the returned account id, and add an `Account(Platform.Epic, accountId, displayName)` if not already present.
6. Report the display name on success.

- [ ] **Step 3: Accounts screen entries**

Add `"Add an Epic account"` and `"Re-authenticate an Epic account"`, both routing into `EpicLoginScreen`. Removing an Epic account must also drop its tokens via `WithoutEpic`.

- [ ] **Step 4: Source construction**

`BuildSources()` adds an `EpicGameSource` whenever any Epic tokens are stored. Steam and Epic then fetch concurrently through the existing `FetchService` with no changes to it — which is the payoff of having built the abstraction in phase 4.

- [ ] **Step 5: Verify and commit**

Run: `dotnet build` → 0 warnings. `dotnet test` → all pass.

---

### Task 6: The actual proof — a live Epic fetch

Everything above is tested against fixtures I authored. This task is where the integration is either true or not.

- [ ] **Step 1: Republish and run with diagnostics**

```powershell
$out = Join-Path $env:TEMP "gamelister-tryout"
dotnet publish src/GameLister.App -c Release -o $out
& (Join-Path $out "GameLister.exe") --diagnose --verbose
```

- [ ] **Step 2: Add the Epic account**

Expected: browser opens, code pastes, display name reported.

**If it fails,** read the diagnostic output before changing anything. The likely failures, in order:
1. Token endpoint moved or client credentials rotated → fix `EpicEndpoints`.
2. Token response field names differ → fix `EpicTokenResponse` and the fixture together.
3. Library endpoint region host differs → fix `EpicEndpoints.LibraryItemsUrl`.
4. Catalog response shape differs → fix the catalog DTO and fixture together.

Every fix updates the fixture too, so the suite keeps pace with reality rather than drifting from it.

- [ ] **Step 3: Fetch**

Expected: the Epic account appears in the fetch summary alongside the 5 Steam accounts, with a plausible game count. Cross-check the number against the Epic launcher's own library page.

- [ ] **Step 4: Confirm idempotency and secrecy**

- A second fetch reports `Added: 0`.
- `secrets.dat` contains neither the access nor refresh token in plaintext.
- No token appears in any console output, including under `--diagnose`.

- [ ] **Step 5: Record the outcome honestly**

Update the confidence statement at the top of this plan to state what was actually observed, including anything that had to be corrected. If Epic integration does not work, say so plainly rather than leaving a plan that implies it does.

---

## Definition of done

- An Epic account can be added by pasting one authorization code.
- Its owned games appear in the unified library, searchable alongside Steam.
- DLC and Unreal Engine assets are excluded.
- Tokens refresh silently; an expired refresh token asks for a fresh login rather than crashing.
- No token is ever printed or stored in plaintext.
- Full suite green, zero warnings.
- **A real Epic library has been fetched at least once.** Without this, the phase is not done regardless of test count.

## Not in this plan

- **Deleting `GameLister/` and `SteamAPIHandler/`** — do it at the start of phase 6, once nothing references them.
- **Release packaging and the history purge** (spec phase 6).
