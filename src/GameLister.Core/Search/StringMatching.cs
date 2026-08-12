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
    /// The initials of each word: "Grand Theft Auto V" becomes "gtav".
    /// </summary>
    /// <remarks>
    /// Exists so abbreviations find things. "gta" is not a prefix, not a substring, not a
    /// whole word, and is an enormous edit distance from "Grand Theft Auto V" — it fails
    /// every other rule, which made searching the way people actually talk about games
    /// return nothing.
    /// Returns an empty string for single-word names, where an initial carries no signal.
    /// </remarks>
    public static string Acronym(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var words = Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length < 2) return string.Empty;

        return string.Concat(words.Select(w => w[0]));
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
