using GameLister.Core.Model;
using GameLister.Core.Search;

namespace GameLister.Tests.Search;

public class SubsequenceScoreTests
{
    [Theory]
    [InlineData("Battlefield V", "bfv")]
    [InlineData("Battlefield 1", "bf1")]
    [InlineData("Grand Theft Auto V", "gta")]
    [InlineData("Counter-Strike: Global Offensive", "csgo")]
    public void Score_MatchesPlausibleAbbreviations(string title, string query)
        => Assert.NotNull(StringMatching.SubsequenceScore(title, query));

    [Fact]
    public void Score_RejectsWhenTheFirstLetterIsNotAWordStart()
    {
        // "att" appears inside "Battlefield" but does not begin a word, so it is not an
        // abbreviation of it. Without this rule almost any letters thread through a title.
        Assert.Null(StringMatching.SubsequenceScore("Battlefield V", "att"));
    }

    [Fact]
    public void Score_RejectsMatchesThatSkipTheFirstWord()
    {
        // Real regression: "gta" threaded through "Spore: Galactic Adventures" as
        // G(alactic) t A(dventures), scoring almost the same as the genuine
        // "bfv" -> "Battlefield V". An abbreviation starts at the title's beginning.
        Assert.Null(StringMatching.SubsequenceScore("Spore: Galactic Adventures", "gta"));
    }

    [Fact]
    public void Score_AllowsSkippingALeadingArticle()
    {
        // "eso" for "The Elder Scrolls Online" is how people actually abbreviate.
        Assert.NotNull(StringMatching.SubsequenceScore("The Elder Scrolls Online", "eso"));
    }

    [Fact]
    public void Score_RejectsLettersNotPresentInOrder()
    {
        Assert.Null(StringMatching.SubsequenceScore("Battlefield V", "vfb"));
        Assert.Null(StringMatching.SubsequenceScore("Battlefield V", "bzz"));
    }

    [Fact]
    public void Score_RejectsQueriesShorterThanThreeCharacters()
    {
        Assert.Null(StringMatching.SubsequenceScore("Battlefield V", "bf"));
        Assert.Equal(3, StringMatching.MinSubsequenceLength);
    }

    [Fact]
    public void Score_AllWordStartsScoresHigherThanLettersFromInsideWords()
    {
        var allInitials = StringMatching.SubsequenceScore("Grand Theft Auto", "gta")!.Value;
        var insideWords = StringMatching.SubsequenceScore("Battlefield V", "bfv")!.Value;

        Assert.True(allInitials > insideWords);
    }
}

public class SubsequenceSearchTests
{
    private static Library BuildLibrary()
    {
        var library = new Library()
            .WithAccount(new Account(Platform.Steam, "76561190000000001", "main")).Value;

        return library.WithGames(Platform.Steam, "76561190000000001",
        [
            new Game("Battlefield V"),
            new Game("Battlefield 1"),
            new Game("Battlefield 4"),
            new Game("Grand Theft Auto V"),
            new Game("Terraria"),
            new Game("Human: Fall Flat"),
            new Game("Spore: Galactic Adventures"),
        ]).Value;
    }

    [Fact]
    public void Search_Bfv_FindsBattlefieldV()
    {
        var hits = GameSearch.Search(BuildLibrary(), "bfv");

        Assert.Contains(hits, h => h.Game.Name == "Battlefield V");
    }

    [Fact]
    public void Search_Bf1_FindsBattlefield1()
    {
        var hits = GameSearch.Search(BuildLibrary(), "bf1");

        Assert.Equal("Battlefield 1", hits[0].Game.Name);
    }

    [Fact]
    public void Search_LiteralMatchStillOutranksAnAbbreviation()
    {
        var hits = GameSearch.Search(BuildLibrary(), "terraria");

        Assert.Equal("Terraria", hits[0].Game.Name);
        Assert.Equal(MatchKind.Exact, hits[0].Kind);
    }

    [Fact]
    public void Search_NonsenseStillReturnsNothing()
    {
        Assert.Empty(GameSearch.Search(BuildLibrary(), "zzzznothing"));
        Assert.Empty(GameSearch.Search(BuildLibrary(), "qqq"));
    }

    [Fact]
    public void Search_AbbreviationDoesNotMatchUnrelatedTitles()
    {
        var hits = GameSearch.Search(BuildLibrary(), "bfv");

        Assert.DoesNotContain(hits, h => h.Game.Name == "Terraria");
        Assert.DoesNotContain(hits, h => h.Game.Name == "Human: Fall Flat");
    }

    [Fact]
    public void Search_Gta_DoesNotDragInTitlesThatMerelyContainTheLetters()
    {
        var hits = GameSearch.Search(BuildLibrary(), "gta");

        Assert.DoesNotContain(hits, h => h.Game.Name == "Spore: Galactic Adventures");
        Assert.Equal("Grand Theft Auto V", hits[0].Game.Name);
    }
}
