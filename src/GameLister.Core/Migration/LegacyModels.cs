namespace GameLister.Core.Migration;

/// <summary>
/// The v2.1 on-disk shape, written by Newtonsoft.Json with default PascalCase naming.
/// These types exist only to read old files and must not be used anywhere else.
/// Every member is nullable because the old writer had no schema guarantees.
/// </summary>
internal sealed record LegacyAccount(string? Name, string? Id);

internal sealed record LegacyGame(string? Name);

internal sealed record LegacyGamesOwner(LegacyAccount? Account, LegacyGame[]? Games);

internal sealed record LegacyProperties(string? Key);
