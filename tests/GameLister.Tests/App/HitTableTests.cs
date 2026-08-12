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

        HitTable.Render(
            console, [Hit("Elden Ring", Platform.Steam, "main_account", MatchKind.Exact)], 1, 236);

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

    [Fact]
    public void RenderAccounts_EmptyLibrary_SaysSo()
    {
        var console = new TestConsole();

        AccountTable.Render(console, new Library());

        Assert.Contains("No accounts yet", console.Output, StringComparison.Ordinal);
    }
}
