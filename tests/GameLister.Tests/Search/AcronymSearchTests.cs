using GameLister.Core.Model;
using GameLister.Core.Search;

namespace GameLister.Tests.Search;

public class AcronymTests
{
    [Theory]
    [InlineData("Grand Theft Auto V", "gtav")]
    [InlineData("Counter-Strike: Global Offensive", "csgo")]
    [InlineData("Red Dead Redemption 2", "rdr2")]
    [InlineData("Team Fortress 2", "tf2")]
    [InlineData("Elden Ring", "er")]
    public void Acronym_TakesTheInitialOfEachWord(string title, string expected)
        => Assert.Equal(expected, StringMatching.Acronym(title));

    [Theory]
    [InlineData("Terraria")]
    [InlineData("VRChat")]
    public void Acronym_SingleWordTitle_IsEmpty(string title)
        => Assert.Empty(StringMatching.Acronym(title));
}

public class AcronymSearchTests
{
    // Titles taken from a real library, with account details omitted.
    private static Library BuildLibrary()
    {
        var library = new Library()
            .WithAccount(new Account(Platform.Steam, "76561190000000001", "main")).Value;

        return library.WithGames(Platform.Steam, "76561190000000001",
        [
            new Game("Grand Theft Auto V"),
            new Game("Grand Theft Auto V Legacy"),
            new Game("Grand Theft Auto V Enhanced"),
            new Game("Counter-Strike: Global Offensive"),
            new Game("Counter-Strike 2"),
            new Game("Red Dead Redemption 2"),
            new Game("Team Fortress 2"),
            new Game("Terraria"),
        ]).Value;
    }

    [Fact]
    public void Search_Gta_FindsGrandTheftAuto()
    {
        var hits = GameSearch.Search(BuildLibrary(), "gta");

        Assert.NotEmpty(hits);
        Assert.All(hits, h => Assert.Contains(
            "Grand Theft Auto", h.Game.Name, StringComparison.Ordinal));
    }

    [Fact]
    public void Search_Gta_RanksTheShortestTitleFirst()
    {
        // "gta" is a closer match to "gtav" than to "gtavl" or "gtave".
        var hits = GameSearch.Search(BuildLibrary(), "gta");

        Assert.Equal("Grand Theft Auto V", hits[0].Game.Name);
        Assert.Equal(MatchKind.Acronym, hits[0].Kind);
    }

    [Theory]
    [InlineData("csgo", "Counter-Strike: Global Offensive")]
    [InlineData("rdr2", "Red Dead Redemption 2")]
    [InlineData("tf2", "Team Fortress 2")]
    public void Search_CommonAbbreviations(string query, string expected)
        => Assert.Contains(GameSearch.Search(BuildLibrary(), query),
            h => h.Game.Name == expected);

    [Fact]
    public void Search_LiteralTextMatchOutranksAnAcronym()
    {
        // A title actually containing the query is the better answer.
        var hits = GameSearch.Search(BuildLibrary(), "counter");

        Assert.Contains("Counter-Strike", hits[0].Game.Name, StringComparison.Ordinal);
        Assert.NotEqual(MatchKind.Acronym, hits[0].Kind);
    }

    [Fact]
    public void Search_SingleLetter_DoesNotMatchEverythingByAcronym()
    {
        var hits = GameSearch.Search(BuildLibrary(), "g");

        Assert.DoesNotContain(hits, h => h.Kind == MatchKind.Acronym);
    }

    [Fact]
    public void Search_NonsenseStillReturnsNothing()
        => Assert.Empty(GameSearch.Search(BuildLibrary(), "zzzznothing"));
}
