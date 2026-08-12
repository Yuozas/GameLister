using System.Text.RegularExpressions;

namespace GameLister.Core.Search;

public static partial class StringMatching
{
    /// <summary>
    /// Below this, a subsequence match is meaningless — two letters thread through
    /// almost any title.
    /// </summary>
    public const int MinSubsequenceLength = 3;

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
    /// Leading words people drop when abbreviating: "The Elder Scrolls Online" is "eso".
    /// </summary>
    private static readonly string[] LeadingArticles = ["the", "a", "an"];

    /// <summary>
    /// True when <paramref name="index"/> is in the title's first word, or its second
    /// when the first is an article people would skip.
    /// </summary>
    private static bool StartsTheTitle(string text, int index)
    {
        var precedingWords = text[..index].Count(c => c == ' ');

        if (precedingWords == 0) return true;
        if (precedingWords > 1) return false;

        var firstWord = text[..text.IndexOf(' ', StringComparison.Ordinal)];

        return LeadingArticles.Contains(firstWord, StringComparer.Ordinal);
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
    /// Scores <paramref name="needle"/> as a subsequence of <paramref name="haystack"/>,
    /// the way a fuzzy file-finder does. Returns null when it is not a subsequence at all.
    /// </summary>
    /// <remarks>
    /// Catches abbreviations built from letters inside words, which initials cannot:
    /// "bfv" is B(attle)F(ield) V. Two constraints keep this from matching half the
    /// library — the first character must begin a word, and the query must be at least
    /// <see cref="MinSubsequenceLength"/> characters. Score rewards letters that start a
    /// word, letters that run consecutively, and matches packed into a short span.
    /// </remarks>
    public static double? SubsequenceScore(string haystack, string needle)
    {
        ArgumentNullException.ThrowIfNull(haystack);
        ArgumentNullException.ThrowIfNull(needle);

        var text = Normalize(haystack);
        var query = Normalize(needle).Replace(" ", string.Empty, StringComparison.Ordinal);

        if (query.Length < MinSubsequenceLength || text.Length == 0) return null;

        // An abbreviation begins at the start of a word, and at the start of the title.
        // Both constraints matter: the first stops any three letters being threaded
        // through a long title, and the second stops "gta" matching "Spore: Galactic
        // Adventures" by skipping the first word — which scores almost identically to
        // the genuine "bfv" -> "Battlefield V".
        // Candidates are searched rather than assumed, so "eso" can start at the 'e' of
        // "Elder" instead of giving up on the 'e' inside "The".
        var first = -1;

        for (var i = text.IndexOf(query[0], 0);
             i >= 0;
             i = text.IndexOf(query[0], i + 1))
        {
            if ((i == 0 || text[i - 1] == ' ') && StartsTheTitle(text, i))
            {
                first = i;
                break;
            }
        }

        if (first < 0) return null;

        var position = first + 1;
        var wordStarts = 1;
        var consecutive = 0;
        var previous = first;
        var last = first;

        foreach (var character in query.Skip(1))
        {
            var index = text.IndexOf(character, position);
            if (index < 0) return null;

            if (index == 0 || text[index - 1] == ' ') wordStarts++;
            if (index == previous + 1) consecutive++;

            previous = index;
            last = index;
            position = index + 1;
        }

        var wordStartRatio = wordStarts / (double)query.Length;
        var density = query.Length / (double)(last - first + 1);
        var consecutiveRatio = consecutive / (double)query.Length;

        return Math.Clamp(
            (0.5 * wordStartRatio) + (0.3 * density) + (0.2 * consecutiveRatio),
            0.0,
            1.0);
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
