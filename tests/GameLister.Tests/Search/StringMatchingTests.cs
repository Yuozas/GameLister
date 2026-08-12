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
