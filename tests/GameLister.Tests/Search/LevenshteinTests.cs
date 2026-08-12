using GameLister.Core.Search;

namespace GameLister.Tests.Search;

public class LevenshteinTests
{
    [Fact]
    public void Distance_IdenticalStrings_IsZero()
    {
        // v2.1 GameLister/Extensions/Levenshtein.cs:35-36 returned 1 here.
        Assert.Equal(0, Levenshtein.Distance("Elden Ring", "Elden Ring"));
    }

    [Fact]
    public void Distance_EmptySource_IsTargetLength()
    {
        // v2.1 returned 0 for any empty input, claiming "" and "abc" are identical.
        Assert.Equal(3, Levenshtein.Distance("", "abc"));
        Assert.Equal(3, Levenshtein.Distance("abc", ""));
    }

    [Fact]
    public void Distance_BothEmpty_IsZero() => Assert.Equal(0, Levenshtein.Distance("", ""));

    [Theory]
    [InlineData("kitten", "sitting", 3)]
    [InlineData("flaw", "lawn", 2)]
    [InlineData("elden", "eldan", 1)]
    public void Distance_KnownPairs(string a, string b, int expected)
        => Assert.Equal(expected, Levenshtein.Distance(a, b));

    [Fact]
    public void Distance_IgnoresCaseByDefault()
        => Assert.Equal(0, Levenshtein.Distance("ELDEN RING", "elden ring"));

    [Fact]
    public void Distance_RespectsCaseWhenAsked()
        => Assert.Equal(2, Levenshtein.Distance("AB", "ab", ignoreCase: false));

    [Fact]
    public void Similarity_IdenticalStrings_IsOne()
        => Assert.Equal(1.0, Levenshtein.Similarity("Elden Ring", "Elden Ring"));

    [Fact]
    public void Similarity_CompletelyDifferent_IsZero()
        => Assert.Equal(0.0, Levenshtein.Similarity("abc", "xyz"));

    [Fact]
    public void Similarity_IsSymmetric()
        => Assert.Equal(
            Levenshtein.Similarity("elden", "eldenring"),
            Levenshtein.Similarity("eldenring", "elden"),
            precision: 10);

    [Fact]
    public void Similarity_CloserStringScoresHigher()
        => Assert.True(
            Levenshtein.Similarity("elden", "eldan") >
            Levenshtein.Similarity("elden", "zzzzz"));
}
