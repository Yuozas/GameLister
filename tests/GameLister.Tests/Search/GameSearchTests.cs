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
        Assert.All(hits.Take(2), h => Assert.Contains("Elden", h.Game.Name, StringComparison.Ordinal));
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
    public void Search_NonsenseQueryReturnsNothing()
    {
        // Regression: at a 0.45 threshold "zzzznothing" matched the game "Everything".
        Assert.Empty(GameSearch.Search(BuildLibrary(), "zzzznothing"));
        Assert.Empty(GameSearch.Search(BuildLibrary(), "qqqqqqqqqq"));
    }

    [Fact]
    public void Search_RealTypoStillMatchesDespiteTheHigherThreshold()
    {
        var hits = GameSearch.Search(BuildLibrary(), "vrchta");

        Assert.Contains(hits, h => h.Game.Name == "VRChat");
    }

    [Fact]
    public void Search_OrdersBySimilarityDescendingWithinTier()
    {
        var hits = GameSearch.Search(BuildLibrary(), "elden");
        var similarities = hits.Where(h => h.Kind == MatchKind.Fuzzy)
                               .Select(h => h.Similarity).ToArray();
        Assert.Equal(similarities.OrderByDescending(s => s), similarities);
    }
}
