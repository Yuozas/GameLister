using GameLister.Core.Model;

namespace GameLister.Core.Sources;

/// <param name="Warning">
/// Set when the fetch succeeded but the result is suspicious — a private profile, for
/// example. v2.1 returned an empty list in that case with no signal at all, so a private
/// profile was indistinguishable from an account that genuinely owns nothing.
/// </param>
public sealed record GameFetchResult(IReadOnlyList<Game> Games, string? Warning)
{
    public static GameFetchResult Ok(IReadOnlyList<Game> games) => new(games, null);

    public static GameFetchResult WithWarning(IReadOnlyList<Game> games, string warning)
    {
        if (string.IsNullOrWhiteSpace(warning))
            throw new ArgumentException("A warning must not be empty.", nameof(warning));

        return new GameFetchResult(games, warning);
    }
}
