using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using GameLister.Core.Secrets;

namespace GameLister.Sources.Epic;

/// <summary>One authenticated Epic account and its tokens.</summary>
public sealed record EpicSession(string AccountId, string DisplayName, EpicTokens Tokens);

/// <summary>
/// Exchanges and refreshes Epic OAuth tokens using the launcher's own client credentials.
/// </summary>
/// <remarks>
/// Unofficial and unsupported by Epic. See <see cref="EpicEndpoints"/>.
/// Nothing here ever writes a token into an exception message or log line — error text
/// comes from Epic's response body, never from the request that carried the credentials.
/// </remarks>
public sealed class EpicAuthClient(HttpClient client)
{
    private const int MaxErrorDetailLength = 300;
    private const int FallbackLifetimeSeconds = 3600;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>Where the user signs in.</summary>
    public static string LoginUrl =>
        "https://www.epicgames.com/id/login?redirectUrl=" +
        Uri.EscapeDataString(EpicEndpoints.RedirectUrl);

    /// <summary>Where the single-use authorization code is displayed after signing in.</summary>
    public static string RedirectUrl => EpicEndpoints.RedirectUrl;

    public Task<EpicSession> ExchangeAuthorizationCodeAsync(
        string authorizationCode, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(authorizationCode);

        return PostTokenAsync(
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["grant_type"] = "authorization_code",
                ["code"] = authorizationCode.Trim(),
                ["token_type"] = "eg1",
            },
            "The authorization code was rejected. Codes are single-use and expire quickly - " +
            "start the login again and paste a fresh one.",
            cancellationToken);
    }

    public Task<EpicSession> RefreshAsync(EpicTokens tokens, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tokens);

        return PostTokenAsync(
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["grant_type"] = "refresh_token",
                ["refresh_token"] = tokens.RefreshToken,
                ["token_type"] = "eg1",
            },
            "The saved Epic login has expired. Please log in again.",
            cancellationToken);
    }

    private async Task<EpicSession> PostTokenAsync(
        Dictionary<string, string> form, string failureHint, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, EpicEndpoints.TokenUrl)
        {
            Content = new FormUrlEncodedContent(form),
        };

        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes(
            $"{EpicEndpoints.LauncherClientId}:{EpicEndpoints.LauncherClientSecret}"));

        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);

        using var response = await client
            .SendAsync(request, cancellationToken)
            .ConfigureAwait(false);

        var body = await response.Content
            .ReadAsStringAsync(cancellationToken)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
            throw new EpicAuthException($"{failureHint} {DescribeError(body)}");

        EpicTokenResponse? token;
        try
        {
            token = JsonSerializer.Deserialize<EpicTokenResponse>(body, Options);
        }
        catch (JsonException exception)
        {
            throw new EpicAuthException(
                "Epic returned a token response that could not be parsed. " +
                "Run with --diagnose to see it.",
                exception);
        }

        if (string.IsNullOrWhiteSpace(token?.AccessToken)
            || string.IsNullOrWhiteSpace(token.RefreshToken)
            || string.IsNullOrWhiteSpace(token.AccountId))
        {
            throw new EpicAuthException(
                "Epic returned a token response missing required fields. The endpoint has " +
                "most likely changed - run with --diagnose to see it.");
        }

        var lifetime = token.ExpiresIn > 0 ? token.ExpiresIn : FallbackLifetimeSeconds;

        return new EpicSession(
            token.AccountId,
            string.IsNullOrWhiteSpace(token.DisplayName) ? token.AccountId : token.DisplayName,
            new EpicTokens(
                token.AccessToken,
                token.RefreshToken,
                DateTimeOffset.UtcNow.AddSeconds(lifetime)));
    }

    /// <summary>
    /// Pulls Epic's own message out of an error body. Deliberately reads only the
    /// response — the request form carries the refresh token and must never be echoed.
    /// </summary>
    private static string DescribeError(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return string.Empty;

        try
        {
            var error = JsonSerializer.Deserialize<EpicErrorResponse>(body, Options);
            if (!string.IsNullOrWhiteSpace(error?.ErrorMessage))
                return $"Epic said: {error.ErrorMessage}";
        }
        catch (JsonException)
        {
            // Fall through to the raw body.
        }

        var detail = body.Trim();
        if (detail.Length > MaxErrorDetailLength)
            detail = detail[..MaxErrorDetailLength] + "...";

        return $"Epic said: {detail}";
    }
}
