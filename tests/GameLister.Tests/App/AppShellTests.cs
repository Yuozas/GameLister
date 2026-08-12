using GameLister.App;
using GameLister.Core.Model;
using GameLister.Core.Storage;
using Spectre.Console.Testing;

namespace GameLister.Tests.App;

/// <summary>
/// Drives the real shell with real keystrokes through Spectre's TestConsole.
/// The unit tests prove the pieces; these prove the app.
/// </summary>
public sealed class AppShellTests : IDisposable
{
    private readonly string _directory =
        Directory.CreateTempSubdirectory("gamelister-shell").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private LibrarySession NewSession() =>
        new(new JsonLibraryStore(Path.Combine(_directory, "library.json")));

    private static TestConsole NewConsole()
    {
        var console = new TestConsole();
        console.Profile.Capabilities.Interactive = true;
        console.Profile.Width = 200;
        return console;
    }

    /// <summary>Menu order: Search, Accounts, Import, Quit.</summary>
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
        SelectMenuItem(console, 3);

        await new AppShell(console, NewSession(), new AppOptions(false)).RunAsync();

        Assert.Contains("What would you like to do?", console.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Shell_ShowsAccountAndGameCounts()
    {
        var session = NewSession();
        session.AddManualAccount("shelf");
        session.ReplaceGames(Platform.Manual, "shelf", [new Game("Elden Ring")]);

        var console = NewConsole();
        SelectMenuItem(console, 3);

        await new AppShell(console, session, new AppOptions(false)).RunAsync();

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
        SelectMenuItem(console, 0);                 // Search
        console.Input.PushTextWithEnter("elden");   // query
        console.Input.PushKey(ConsoleKey.Enter);    // empty query returns to menu
        SelectMenuItem(console, 3);                 // Quit

        await new AppShell(console, session, new AppOptions(false)).RunAsync();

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

        SelectMenuItem(console, 2);                 // Import
        console.Input.PushTextWithEnter(legacy);    // folder
        SelectMenuItem(console, 3);                 // Quit

        await new AppShell(console, session, new AppOptions(false)).RunAsync();

        Assert.Contains("Imported.", console.Output, StringComparison.Ordinal);
        Assert.Equal(3, session.Current.Accounts.Count);
        Assert.Equal(4, session.TotalGames);
    }

    [Fact]
    public async Task Shell_ImportingMissingFolder_ShowsErrorAndKeepsRunning()
    {
        var console = NewConsole();

        SelectMenuItem(console, 2);                                       // Import
        console.Input.PushTextWithEnter(Path.Combine(_directory, "nope")); // bad folder
        SelectMenuItem(console, 3);                                       // Quit

        await new AppShell(console, NewSession(), new AppOptions(false)).RunAsync();

        Assert.Contains("does not exist", console.Output, StringComparison.Ordinal);
    }
}
