namespace GameLister.Core.Search;

public static class Levenshtein
{
    /// <summary>
    /// Edit distance: the number of single-character insertions, deletions or
    /// substitutions needed to turn <paramref name="a"/> into <paramref name="b"/>.
    /// </summary>
    /// <remarks>
    /// Two v2.1 defects are fixed here, both of which were masked by early returns in
    /// the only caller and so never surfaced:
    /// identical strings returned 1 instead of 0, and any empty input returned 0 —
    /// claiming "" and "abc" are identical — instead of the other string's length.
    /// </remarks>
    public static int Distance(string a, string b, bool ignoreCase = true)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);

        if (a.Length == 0) return b.Length;
        if (b.Length == 0) return a.Length;

        if (ignoreCase)
        {
            a = a.ToLowerInvariant();
            b = b.ToLowerInvariant();
        }

        if (string.Equals(a, b, StringComparison.Ordinal)) return 0;

        // Two rows are enough; the full matrix v2.1 allocated is never needed.
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];

        for (var j = 0; j <= b.Length; j++)
            previous[j] = j;

        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;

            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(
                    Math.Min(current[j - 1] + 1, previous[j] + 1),
                    previous[j - 1] + cost);
            }

            (previous, current) = (current, previous);
        }

        return previous[b.Length];
    }

    /// <summary>
    /// Similarity from 0.0 (nothing in common) to 1.0 (identical), case-insensitive.
    /// </summary>
    public static double Similarity(string a, string b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);

        var longest = Math.Max(a.Length, b.Length);
        if (longest == 0) return 1.0;

        return 1.0 - (Distance(a, b) / (double)longest);
    }
}
