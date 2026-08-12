using System.Globalization;
using System.Net;
using System.Text.Json;
using GameLister.Core.Model;
using GameLister.Core.Sources;

namespace GameLister.Sources.Steam;

/// <summary>
/// Reads owned games from the Steam Web API.
/// </summary>
/// <remarks>
/// Four v2.1 defects are addressed here. The <see cref="HttpClient"/> is injected rather
/// than constructed per request; non-2xx responses read the body so Steam's own error
/// text survives instead of being discarded by <c>GetStreamAsync</c>; the SteamID64 is
/// validated before any request; and a private profile is reported rather than returning
/// an empty list that looks identical to success.
/// </remarks>
public sealed class SteamGameSource : IGameSource
{
    private const string BaseUrl =
        "https://api.steampowered.com/IPlayerService/GetOwnedGames/v1/";

    private const int MaxErrorDetailLength = 300;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly HttpClient _client;
    private readonly string _apiKey;

    public SteamGameSource(HttpClient client, string apiKey)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);

        _client = client;
        _apiKey = apiKey;
    }

    public Platform Platform => Platform.Steam;

    public async Task<GameFetchResult> FetchOwnedGamesAsync(
        Account account, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);

        if (!SteamId.IsValid(account.Id))
        {
            throw new SteamApiException(
                $"'{account.Name}' has an invalid Steam id ('{account.Id}'). " +
                "A SteamID64 is exactly 17 digits.");
        }

        using var response = await _client
            .GetAsync(BuildUrl(account.Id), cancellationToken)
            .ConfigureAwait(false);

        var body = await response.Content
            .ReadAsStringAsync(cancellationToken)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
            throw new SteamApiException(BuildHttpError(response.StatusCode, body));

        SteamOwnedGamesRoot? root;
        try
        {
            root = JsonSerializer.Deserialize<SteamOwnedGamesRoot>(body, Options);
        }
        catch (JsonException exception)
        {
            throw new SteamApiException(
                $"Steam returned a response for '{account.Name}' that could not be parsed.",
                exception);
        }

        var payload = root?.Response;

        // {"response":{}} is Steam's answer for a private or non-existent profile.
        if (payload?.Games is null)
        {
            return GameFetchResult.WithWarning(
                [],
                $"'{account.Name}' returned no game list. The profile is probably private, " +
                "or the Steam id is wrong.");
        }

        var games = payload.Games
            .Where(g => !string.IsNullOrWhiteSpace(g.Name))
            .Select(g => new Game(
                g.Name,
                g.AppId.ToString(CultureInfo.InvariantCulture),
                g.PlaytimeForever))
            .ToArray();

        return GameFetchResult.Ok(games);
    }

    private string BuildUrl(string steamId)
    {
        // Built by hand. v2.1 referenced Microsoft.AspNetCore.WebUtilities for this alone.
        var query = string.Join('&',
        [
            $"key={Uri.EscapeDataString(_apiKey)}",
            $"steamid={Uri.EscapeDataString(steamId)}",
            "include_appinfo=1",
            "include_played_free_games=1",
        ]);

        return $"{BaseUrl}?{query}";
    }

    private static string BuildHttpError(HttpStatusCode status, string body)
    {
        var reason = status switch
        {
            HttpStatusCode.Forbidden =>
                "Steam rejected the request - the API key is most likely wrong or expired.",
            HttpStatusCode.TooManyRequests =>
                "Steam is rate limiting. Wait a little and try again.",
            _ => "Steam returned an error.",
        };

        var detail = string.IsNullOrWhiteSpace(body) ? "(no detail)" : body.Trim();
        if (detail.Length > MaxErrorDetailLength)
            detail = detail[..MaxErrorDetailLength] + "...";

        return $"{reason} (HTTP {(int)status}) {detail}";
    }
}
