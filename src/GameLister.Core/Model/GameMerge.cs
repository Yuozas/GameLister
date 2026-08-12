using GameLister.Core.Search;

namespace GameLister.Core.Model;

/// <summary>
/// Combines two lists of games into one, treating the same game listed twice as one game.
/// </summary>
/// <remarks>
/// The subtlety this exists to handle: a game can be known by a platform id, by a name,
/// or by both, and the same game may appear on each side with different information.
/// A v2.1 import supplies names only; a Steam fetch supplies names <em>and</em> appids.
/// Keying naively on <c>PlatformId ?? Name</c> puts those in two separate key spaces, so
/// "Terraria" (no id) and "Terraria" (appid 105600) look like different games and every
/// migrated game duplicates on the first fetch.
/// Two games are therefore the same when their platform ids match, or when their
/// normalised names match. Ids win over names, because publishers rename games but
/// appids are stable.
/// </remarks>
public static class GameMerge
{
    /// <summary>
    /// Merges <paramref name="incoming"/> over <paramref name="existing"/>.
    /// Incoming entries win on conflict, since they are the fresher, id-carrying copy.
    /// Both sides are internally deduplicated, so a library already damaged by the older
    /// keying is repaired rather than preserved.
    /// </summary>
    public static IReadOnlyList<Game> Merge(
        IReadOnlyList<Game> existing, IReadOnlyList<Game> incoming)
    {
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(incoming);

        var merged = new List<Game>();
        var byId = new Dictionary<string, int>(StringComparer.Ordinal);
        var byName = new Dictionary<string, int>(StringComparer.Ordinal);

        // Incoming first so it wins on conflict and leads the resulting order.
        foreach (var game in incoming.Concat(existing))
            Add(merged, byId, byName, game);

        return merged;
    }

    private static void Add(
        List<Game> merged,
        Dictionary<string, int> byId,
        Dictionary<string, int> byName,
        Game game)
    {
        var nameKey = StringMatching.Normalize(game.Name);

        var existingIndex = game.PlatformId is not null && byId.TryGetValue(game.PlatformId, out var idIndex)
            ? idIndex
            : byName.TryGetValue(nameKey, out var nameIndex) ? nameIndex : -1;

        if (existingIndex >= 0)
        {
            // Already present. Fill in anything the stored copy is missing — that is how
            // a migrated name-only game gains its appid, and how a manually added game
            // picks up playtime once the platform reports it. Never overwrite a known
            // value with null.
            var stored = merged[existingIndex];

            if (stored.PlatformId is null && game.PlatformId is not null)
            {
                stored = stored with { PlatformId = game.PlatformId };
                byId[game.PlatformId] = existingIndex;
            }

            if (stored.PlaytimeMinutes is null && game.PlaytimeMinutes is not null)
                stored = stored with { PlaytimeMinutes = game.PlaytimeMinutes };

            merged[existingIndex] = stored;

            return;
        }

        merged.Add(game);
        var index = merged.Count - 1;

        if (game.PlatformId is not null) byId[game.PlatformId] = index;
        byName[nameKey] = index;
    }
}
