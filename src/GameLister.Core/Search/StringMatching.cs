using System.Text.RegularExpressions;

namespace GameLister.Core.Search;

public static partial class StringMatching
{
    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonAlphanumeric();

    /// <summary>
    /// Lowercases, replaces every run of non-alphanumeric characters with a single
    /// space, and trims. Makes "Half-Life: Alyx" and "half life alyx" comparable.
    /// </summary>
    public static string Normalize(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return NonAlphanumeric().Replace(text.ToLowerInvariant(), " ").Trim();
    }

    /// <summary>
    /// True when every word of <paramref name="needle"/> appears as a whole word in
    /// <paramref name="haystack"/>, in any order.
    /// </summary>
    /// <remarks>
    /// An empty needle matches nothing. v2.1 returned true for an empty search term,
    /// so an empty query matched every game in the library.
    /// </remarks>
    public static bool AllWordsExist(string haystack, string needle)
    {
        ArgumentNullException.ThrowIfNull(haystack);
        ArgumentNullException.ThrowIfNull(needle);

        var needleWords = Normalize(needle).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (needleWords.Length == 0) return false;

        var haystackWords = Normalize(haystack)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .ToHashSet(StringComparer.Ordinal);

        return needleWords.All(haystackWords.Contains);
    }
}
