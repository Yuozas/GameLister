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
        => new(new JsonLibraryStore(Path.Combine(_directory, "library.json")), new InMemorySecretStore());

    private sealed class FakeSource(Platform platform, Func<Account, GameFetchResult> handler)
        : IGameSource
    {
        public Platform Platform => platform;

        public Task<GameFetchResult> FetchOwnedGamesAsync(
            Account account, CancellationToken cancellationToken)
            => Task.FromResult(handler(account));
    }

    private static LibrarySession WithSteamAccount(
        LibrarySession session, string id, string name)
    {
        session.AddAccount(Platform.Steam, id, name);
        return session;
    }

    [Fact]
    public async Task FetchAll_AddsGamesToMatchingAccount()
    {
        var session = WithSteamAccount(NewSession(), "76561190000000001", "tester");

        var source = new FakeSource(
            Platform.Steam, _ => GameFetchResult.Ok([new Game("Terraria", "100001")]));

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
        var source = new FakeSource(
            Platform.Steam, _ => GameFetchResult.Ok([new Game("Terraria", "100001")]));

        await FetchService.FetchAllAsync(session, [source], null, CancellationToken.None);
        var second = await FetchService.FetchAllAsync(
            session, [source], null, CancellationToken.None);

        Assert.Equal(0, second[0].Added);
        Assert.Equal(1, session.TotalGames);
    }

    [Fact]
    public async Task FetchAll_SurfacesWarnings()
    {
        var session = WithSteamAccount(NewSession(), "76561190000000001", "tester");
        var source = new FakeSource(
            Platform.Steam, _ => GameFetchResult.WithWarning([], "profile is private"));

        var outcomes = await FetchService.FetchAllAsync(
            session, [source], null, CancellationToken.None);

        Assert.Equal("profile is private", outcomes[0].Warning);
    }

    [Fact]
    public async Task FetchAll_OneAccountFailing_DoesNotAbortTheOthers()
    {
        var session = NewSession();
        session.AddAccount(Platform.Steam, "76561190000000001", "good");
        session.AddAccount(Platform.Steam, "76561190000000002", "bad");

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
    public async Task FetchAll_MergesWithExistingGamesRatherThanReplacing()
    {
        var session = WithSteamAccount(NewSession(), "76561190000000001", "tester");
        session.ReplaceGames(
            Platform.Steam, "76561190000000001", [new Game("Manually Added")]);

        var source = new FakeSource(
            Platform.Steam, _ => GameFetchResult.Ok([new Game("Terraria", "100001")]));

        await FetchService.FetchAllAsync(session, [source], null, CancellationToken.None);

        Assert.Equal(2, session.TotalGames);
    }

    [Fact]
    public async Task FetchAll_ReportsProgressPerAccount()
    {
        var session = WithSteamAccount(NewSession(), "76561190000000001", "tester");
        var source = new FakeSource(Platform.Steam, _ => GameFetchResult.Ok([]));

        var seen = new List<Account>();
        var progress = new Progress<Account>(seen.Add);

        await FetchService.FetchAllAsync(session, [source], progress, CancellationToken.None);

        // Progress<T> posts asynchronously; give the sync context a beat to drain.
        await Task.Delay(100);
        Assert.Single(seen);
    }
}

