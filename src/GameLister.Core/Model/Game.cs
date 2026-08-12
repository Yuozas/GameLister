namespace GameLister.Core.Model;

/// <param name="Name">Display name as reported by the platform, or as typed manually.</param>
/// <param name="PlatformId">
/// Steam appid or Epic catalogItemId. Null for manually entered games.
/// Present so deduplication can key on a stable id instead of a display title,
/// which changes when a publisher renames or re-releases a game.
/// </param>
/// <param name="PlaytimeMinutes">
/// Total minutes played, when the platform reports it. Null means unknown, which is
/// different from zero — Epic does not expose playtime, and a manually added game has
/// none. Steam has always returned this; v2.1 parsed it and threw it away.
/// </param>
public sealed record Game(
    string Name,
    string? PlatformId = null,
    int? PlaytimeMinutes = null)
{
    public bool NeverPlayed => PlaytimeMinutes == 0;
}
