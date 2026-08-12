using GameLister.Core.Model;

namespace GameLister.Core.Sources;

public interface IGameSource
{
    Platform Platform { get; }

    /// <summary>Fetches the games owned by <paramref name="account"/>.</summary>
    /// <exception cref="GameSourceException">The fetch failed.</exception>
    Task<GameFetchResult> FetchOwnedGamesAsync(
        Account account, CancellationToken cancellationToken);
}

/// <summary>
/// A game source failed in a way the user cannot correct inline.
/// </summary>
/// <remarks>
/// Typed so the UI can say what actually went wrong. v2.1 collapsed a private profile,
/// a bad API key and a rate limit into one message: "Failed to fetch games, unhandled
/// exception...".
/// </remarks>
public class GameSourceException : Exception
{
    public GameSourceException()
    {
    }

    public GameSourceException(string message) : base(message)
    {
    }

    public GameSourceException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
