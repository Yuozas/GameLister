namespace GameLister.Core.Model;

/// <param name="Name">Display name as reported by the platform, or as typed manually.</param>
/// <param name="PlatformId">
/// Steam appid or Epic catalogItemId. Null for manually entered games.
/// Present so deduplication can key on a stable id instead of a display title,
/// which changes when a publisher renames or re-releases a game.
/// </param>
public sealed record Game(string Name, string? PlatformId = null);
