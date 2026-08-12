using GameLister.Core.Model;

namespace GameLister.Core.Search;

/// <summary>
/// Ranked search across every account on every platform.
/// </summary>
/// <remarks>
/// v2.1 sorted by similarity <em>ascending</em> in two places and applied neither a
/// threshold nor a cap, so every query printed the entire library worst-match-first
/// with the best result scrolled off the bottom of the terminal.
/// </remarks>
public static class GameSearch
{
    /// <summary>
    /// Fuzzy hits below this similarity are dropped rather than padding results with noise.
    /// </summary>
    /// <remarks>
    /// Raised from 0.45 after real use: searching "zzzznothing" returned "Everything" at
    /// 45%, which is not a match — at that similarity most characters differ. 0.55 keeps
    /// genuine typos ("teraria" finds both Terraria at 88% and TERA at 57%) while letting
    /// a nonsense query correctly return nothing.
    /// </remarks>
    private const double FuzzyThreshold = 0.55;

    /// <summary>
    /// A single letter matches far too many titles to be a useful acronym.
    /// </summary>
    private const int MinAcronymQueryLength = 2;

    /// <summary>
    /// Subsequence hits below this are letters that merely happen to appear in order,
    /// rather than a plausible abbreviation.
    /// </summary>
    private const double SubsequenceThreshold = 0.4;

    public const int DefaultLimit = 20;

    public static IReadOnlyList<SearchHit> Search(
        Library library, string query, int limit = DefaultLimit)
    {
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

        var normalizedQuery = StringMatching.Normalize(query);
        if (normalizedQuery.Length == 0) return [];

        var hits = new List<SearchHit>();

        foreach (var accountLibrary in library.Accounts)
        {
            foreach (var game in accountLibrary.Games)
            {
                var classified = Classify(game.Name, query, normalizedQuery);
                if (classified is null) continue;

                var (kind, similarity) = classified.Value;
                hits.Add(new SearchHit(game, accountLibrary.Account, kind, similarity));
            }
        }

        return
        [
            .. hits
                .OrderBy(h => h.Kind)
                .ThenByDescending(h => h.Similarity)
                .ThenBy(h => h.Game.Name, StringComparer.OrdinalIgnoreCase)
                .Take(limit)
        ];
    }

    private static (MatchKind Kind, double Similarity)? Classify(
        string gameName, string rawQuery, string normalizedQuery)
    {
        var normalizedName = StringMatching.Normalize(gameName);
        var similarity = Levenshtein.Similarity(normalizedName, normalizedQuery);

        if (string.Equals(normalizedName, normalizedQuery, StringComparison.Ordinal))
            return (MatchKind.Exact, 1.0);

        if (normalizedName.StartsWith(normalizedQuery, StringComparison.Ordinal))
            return (MatchKind.StartsWith, similarity);

        if (normalizedName.Contains(normalizedQuery, StringComparison.Ordinal))
            return (MatchKind.Contains, similarity);

        if (StringMatching.AllWordsExist(gameName, rawQuery))
            return (MatchKind.AllWords, similarity);

        // "gta" finds "Grand Theft Auto V". Ranked below real text matches, because a
        // game whose title literally contains the query is the better answer.
        if (normalizedQuery.Length >= MinAcronymQueryLength)
        {
            var acronym = StringMatching.Acronym(gameName);

            if (acronym.Length > 0
                && acronym.StartsWith(normalizedQuery, StringComparison.Ordinal))
            {
                // Similarity to the full acronym, so "gta" ranks "Grand Theft Auto V"
                // above "Grand Theft Auto V Legacy".
                return (MatchKind.Acronym, Levenshtein.Similarity(acronym, normalizedQuery));
            }
        }

        // "bfv" for Battlefield V — letters taken from inside words, which initials miss.
        var subsequence = StringMatching.SubsequenceScore(gameName, normalizedQuery);
        if (subsequence >= SubsequenceThreshold)
            return (MatchKind.Subsequence, subsequence.Value);

        return similarity >= FuzzyThreshold ? (MatchKind.Fuzzy, similarity) : null;
    }
}
