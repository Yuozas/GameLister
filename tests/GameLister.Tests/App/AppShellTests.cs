using GameLister.App;
using GameLister.App.Screens;
using GameLister.Core.Model;
using GameLister.Core.Sources;
using GameLister.Core.Storage;
using GameLister.Sources.Epic;
using Spectre.Console.Testing;

namespace GameLister.Tests.App;

/// <summary>
/// Drives the real shell with real keystrokes through Spectre's TestConsole.
/// The unit tests prove the pieces; these prove the app.
/// </summary>
public sealed class AppShellTests : IDisposable
{
    // Menu order: Search, Accounts, Fetch, Import, Settings, Quit.
    private const int MenuSearch = 0;
    private const int MenuFetch = 2;
    private const int MenuImport = 3;
    private const int MenuQuit = 5;

    private readonly string _directory =
        Directory.CreateTempSubdirectory("gamelister-shell").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private LibrarySession NewSession() =>
        new(new JsonLibraryStore(Path.Combine(_directory, "library.json")), new InMemorySecretStore());

    private static TestConsole NewConsole()
    {
        var console = new TestConsole();
        console.Profile.Capabilities.Interactive = true;
        console.Profile.Width = 200;
        return console;
    }

    private static AppShell NewShell(
        TestConsole console,
        LibrarySession session,
        IReadOnlyList<IGameSource>? sources = null)
    {
        var secrets = new InMemorySecretStore();

        return new AppShell(
            console,
            session,
            secrets,
            () => sources ?? [],
            () => new EpicLoginScreen(
                console, session, secrets, new EpicAuthClient(new HttpClient())),
            new AppOptions(Verbose: false, Diagnose: false, Query: null));
    }

    private static void SelectMenuItem(TestConsole console, int index)
    {
        for (var i = 0; i < index; i++)
            console.Input.PushKey(ConsoleKey.DownArrow);

        console.Input.PushKey(ConsoleKey.Enter);
    }

    [Fact]
    public async Task Shell_QuitsFromMenu()
    {
        var console = NewConsole();
        SelectMenuItem(console, MenuQuit);

        await NewShell(console, NewSession()).RunAsync();

        Assert.Contains("What would you like to do?", console.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Shell_ShowsAccountAndGameCounts()
    {
        var session = NewSession();
        session.AddManualAccount("shelf");
        session.ReplaceGames(Platform.Manual, "shelf", [new Game("Elden Ring")]);

        var console = NewConsole();
        SelectMenuItem(console, MenuQuit);

        await NewShell(console, session).RunAsync();

        Assert.Contains("1 account(s)", console.Output, StringComparison.Ordinal);
        Assert.Contains("1 game(s)", console.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Shell_SearchFindsGameAndReturnsToMenu()
    {
        var session = NewSession();
        session.AddManualAccount("shelf");
        session.ReplaceGames(
            Platform.Manual, "shelf", [new Game("Elden Ring"), new Game("VRChat")]);

        var console = NewConsole();
        SelectMenuItem(console, MenuSearch);
        console.Input.PushTextWithEnter("elden");   // query
        console.Input.PushKey(ConsoleKey.Enter);    // empty query returns to the menu
        SelectMenuItem(console, MenuQuit);

        await NewShell(console, session).RunAsync();

        Assert.Contains("Elden Ring", console.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("VRChat", console.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Shell_ImportsLegacyFolderEndToEnd()
    {
        var legacy = Path.Combine(_directory, "v21");
        Directory.CreateDirectory(legacy);
        File.Copy(
            Path.Combine("Fixtures", "legacy-steam.json"),
            Path.Combine(legacy, "SteamGamesOwned.hahaha69joke"));

        var session = NewSession();
        var console = NewConsole();

        SelectMenuItem(console, MenuImport);
        console.Input.PushTextWithEnter(legacy);
        SelectMenuItem(console, MenuQuit);

        await NewShell(console, session).RunAsync();

        Assert.Contains("Imported.", console.Output, StringComparison.Ordinal);
        Assert.Equal(3, session.Current.Accounts.Count);
        Assert.Equal(4, session.TotalGames);
    }

    [Fact]
    public async Task Shell_ImportingMissingFolder_ShowsErrorAndKeepsRunning()
    {
        var console = NewConsole();

        SelectMenuItem(console, MenuImport);
        console.Input.PushTextWithEnter(Path.Combine(_directory, "nope"));
        SelectMenuItem(console, MenuQuit);

        await NewShell(console, NewSession()).RunAsync();

        Assert.Contains("does not exist", console.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Shell_FetchWithNoApiKey_ExplainsRatherThanFailing()
    {
        var console = NewConsole();

        SelectMenuItem(console, MenuFetch);
        SelectMenuItem(console, MenuQuit);

        await NewShell(console, NewSession()).RunAsync();

        Assert.Contains("No sources are configured", console.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Shell_FetchUpdatesLibraryAndReportsPerAccount()
    {
        var session = NewSession();
        session.AddAccount(Platform.Steam, "76561190000000001", "tester");

        var source = new FakeGameSource(
            Platform.Steam, _ => GameFetchResult.Ok([new Game("Terraria", "100001")]));

        var console = NewConsole();
        SelectMenuItem(console, MenuFetch);
        SelectMenuItem(console, MenuQuit);

        await NewShell(console, session, [source]).RunAsync();

        Assert.Equal(1, session.TotalGames);
        Assert.Contains("tester", console.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Shell_FetchFailure_ReportsWithoutCrashing()
    {
        var session = NewSession();
        session.AddAccount(Platform.Steam, "76561190000000001", "tester");

        var source = new FakeGameSource(
            Platform.Steam, _ => throw new GameSourceException("Steam said no"));

        var console = NewConsole();
        SelectMenuItem(console, MenuFetch);
        SelectMenuItem(console, MenuQuit);

        await NewShell(console, session, [source]).RunAsync();

        Assert.Contains("Steam said no", console.Output, StringComparison.Ordinal);
    }

    private sealed class FakeGameSource(
        Platform platform, Func<Account, GameFetchResult> handler) : IGameSource
    {
        public Platform Platform => platform;

        public Task<GameFetchResult> FetchOwnedGamesAsync(
            Account account, CancellationToken cancellationToken)
            => Task.FromResult(handler(account));
    }
}

