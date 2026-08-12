using System.Text.Json.Serialization;

namespace GameLister.Sources.Steam;

internal sealed class SteamOwnedGamesRoot
{
    [JsonPropertyName("response")]
    public SteamOwnedGamesResponse? Response { get; init; }
}

internal sealed class SteamOwnedGamesResponse
{
    // Nullable on purpose: Steam answers a private profile with {"response":{}}, and
    // "absent" is meaningfully different from "zero games".
    [JsonPropertyName("game_count")]
    public int? GameCount { get; init; }

    [JsonPropertyName("games")]
    public IReadOnlyList<SteamGameDto>? Games { get; init; }
}

internal sealed class SteamGameDto
{
    [JsonPropertyName("appid")]
    public long AppId { get; init; }

    [JsonPropertyName("name")]
    public string Name { get; init; } = string.Empty;

    [JsonPropertyName("playtime_forever")]
    public int PlaytimeForever { get; init; }
}
