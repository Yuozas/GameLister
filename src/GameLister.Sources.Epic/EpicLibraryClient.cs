using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using GameLister.Core.Model;
using GameLister.Core.Sources;

namespace GameLister.Sources.Epic;

/// <summary>
/// Reads an Epic account's owned games.
/// </summary>
/// <remarks>
/// Two stages, because Epic splits them. The library endpoint returns <em>entitlements</em>
/// — catalog ids and namespaces, cursor-paginated — and carries no display names. Names
/// come from a second, bulk call to the catalog service. That list also contains things
/// that are not games: DLC, Unreal Engine assets and plugins, all of which are filtered
/// out by catalog category.
/// </remarks>
public sealed class EpicLibraryClient(HttpClient client)
{
    /// <summary>
    /// Hard stop on paging. A cursor that never clears would otherwise spin forever.
    /// </summary>
    public const int MaxPages = 50;

    /// <summary>Catalog ids per bulk request. Long URLs are rejected.</summary>
    private const int CatalogChunkSize = 50;

    private const int MaxErrorDetailLength = 300;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    // A record is a game when the catalog says "games" and does not say it is an add-on.
    private static readonly string[] GameCategories = ["games"];
    private static readonly string[] ExcludedCategories = ["addons", "dlc", "digitalextras"];

    public async Task<IReadOnlyList<Game>> GetOwnedGamesAsync(
        string accessToken, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accessToken);

        var catalogIds = await GetEntitlementIdsAsync(accessToken, cancellationToken)
            .ConfigureAwait(false);

        if (catalogIds.Count == 0) return [];

        var catalog = await ResolveCatalogAsync(accessToken, catalogIds, cancellationToken)
            .ConfigureAwait(false);

        var games = new List<Game>();

        foreach (var catalogId in catalogIds)
        {
            // A record with no catalog entry is skipped rather than given an invented name.
            if (!catalog.TryGetValue(catalogId, out var item)) continue;
            if (string.IsNullOrWhiteSpace(item.Title)) continue;
            if (!IsGame(item)) continue;

            games.Add(new Game(item.Title, catalogId));
        }

        return games;
    }

    private async Task<List<string>> GetEntitlementIdsAsync(
        string accessToken, CancellationToken cancellationToken)
    {
        var ids = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        string? cursor = null;

        for (var page = 0; page < MaxPages; page++)
        {
            var url = cursor is null
                ? EpicEndpoints.LibraryItemsUrl
                : $"{EpicEndpoints.LibraryItemsUrl}?cursor={Uri.EscapeDataString(cursor)}";

            var body = await GetAsync(url, accessToken, cancellationToken).ConfigureAwait(false);
            var parsed = Deserialize<EpicLibraryPage>(body, "library");

            foreach (var record in parsed?.Records ?? [])
            {
                if (string.IsNullOrWhiteSpace(record.CatalogItemId)) continue;
                if (seen.Add(record.CatalogItemId)) ids.Add(record.CatalogItemId);
            }

            cursor = parsed?.ResponseMetadata?.NextCursor;
            if (string.IsNullOrWhiteSpace(cursor)) break;
        }

        return ids;
    }

    private async Task<Dictionary<string, EpicCatalogItem>> ResolveCatalogAsync(
        string accessToken, List<string> catalogIds, CancellationToken cancellationToken)
    {
        var resolved = new Dictionary<string, EpicCatalogItem>(StringComparer.Ordinal);

        foreach (var chunk in catalogIds.Chunk(CatalogChunkSize))
        {
            var query = string.Join('&', chunk.Select(id => $"id={Uri.EscapeDataString(id)}"));
            var url = $"{EpicEndpoints.CatalogBulkUrl}?{query}&includeDLCDetails=false" +
                      "&includeMainGameDetails=false&country=US&locale=en";

            var body = await GetAsync(url, accessToken, cancellationToken).ConfigureAwait(false);
            var parsed = Deserialize<Dictionary<string, EpicCatalogItem>>(body, "catalog");

            foreach (var (key, value) in parsed ?? [])
                resolved[key] = value;
        }

        return resolved;
    }

    private async Task<string> GetAsync(
        string url, string accessToken, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("bearer", accessToken);

        using var response = await client
            .SendAsync(request, cancellationToken)
            .ConfigureAwait(false);

        var body = await response.Content
            .ReadAsStringAsync(cancellationToken)
            .ConfigureAwait(false);

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            throw new EpicAuthException(
                "Epic rejected the saved login. Please log in again.");
        }

        if (!response.IsSuccessStatusCode)
        {
            var detail = body.Trim();
            if (detail.Length > MaxErrorDetailLength)
                detail = detail[..MaxErrorDetailLength] + "...";

            throw new GameSourceException(
                $"Epic returned an error. (HTTP {(int)response.StatusCode}) {detail}");
        }

        return body;
    }

    private static bool IsGame(EpicCatalogItem item)
    {
        var paths = (item.Categories ?? [])
            .Select(c => c.Path)
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p!.ToLowerInvariant())
            .ToArray();

        if (paths.Any(ExcludedCategories.Contains)) return false;

        return paths.Any(GameCategories.Contains);
    }

    private static T? Deserialize<T>(string body, string what)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(body, Options);
        }
        catch (JsonException exception)
        {
            throw new GameSourceException(
                $"Epic's {what} response could not be parsed. The endpoint has most likely " +
                "changed - run with --diagnose to see it.",
                exception);
        }
    }
}
