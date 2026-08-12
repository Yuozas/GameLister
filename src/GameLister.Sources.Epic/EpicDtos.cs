using System.Text.Json.Serialization;

namespace GameLister.Sources.Epic;

// These shapes are community knowledge, not documented by Epic. Every field is nullable
// so that a shape change surfaces as a clear "missing required field" message rather
// than a NullReferenceException from somewhere deep in the call stack.

internal sealed class EpicTokenResponse
{
    [JsonPropertyName("access_token")]
    public string? AccessToken { get; init; }

    [JsonPropertyName("refresh_token")]
    public string? RefreshToken { get; init; }

    [JsonPropertyName("expires_in")]
    public int ExpiresIn { get; init; }

    [JsonPropertyName("account_id")]
    public string? AccountId { get; init; }

    [JsonPropertyName("displayName")]
    public string? DisplayName { get; init; }
}

internal sealed class EpicErrorResponse
{
    [JsonPropertyName("errorMessage")]
    public string? ErrorMessage { get; init; }

    [JsonPropertyName("errorCode")]
    public string? ErrorCode { get; init; }
}

internal sealed class EpicLibraryPage
{
    [JsonPropertyName("records")]
    public IReadOnlyList<EpicLibraryRecord>? Records { get; init; }

    [JsonPropertyName("responseMetadata")]
    public EpicResponseMetadata? ResponseMetadata { get; init; }
}

internal sealed class EpicResponseMetadata
{
    [JsonPropertyName("nextCursor")]
    public string? NextCursor { get; init; }
}

internal sealed class EpicLibraryRecord
{
    [JsonPropertyName("catalogItemId")]
    public string? CatalogItemId { get; init; }

    [JsonPropertyName("namespace")]
    public string? Namespace { get; init; }

    [JsonPropertyName("appName")]
    public string? AppName { get; init; }
}

internal sealed class EpicCatalogItem
{
    [JsonPropertyName("title")]
    public string? Title { get; init; }

    [JsonPropertyName("categories")]
    public IReadOnlyList<EpicCatalogCategory>? Categories { get; init; }
}

internal sealed class EpicCatalogCategory
{
    [JsonPropertyName("path")]
    public string? Path { get; init; }
}
