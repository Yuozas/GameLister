namespace GameLister.Core.Secrets;

/// <summary>
/// Epic OAuth tokens for one Epic account.
/// </summary>
/// <remarks>
/// The refresh token grants access to the account, so this is only ever persisted
/// through an <see cref="ISecretStore"/>, never written to the library or logged.
/// </remarks>
public sealed record EpicTokens(string AccessToken, string RefreshToken, DateTimeOffset ExpiresAt)
{
    /// <summary>
    /// Treats near-expiry as expired, so a fetch does not race the clock and fail
    /// halfway through with a 401.
    /// </summary>
    public bool IsExpired => DateTimeOffset.UtcNow >= ExpiresAt - TimeSpan.FromMinutes(2);
}

/// <param name="EpicAccounts">Tokens keyed by Epic account id — one user may add several.</param>
public sealed record AppSecrets(
    string? SteamApiKey,
    IReadOnlyDictionary<string, EpicTokens>? EpicAccounts)
{
    public static AppSecrets Empty { get; } = new(null, null);

    public EpicTokens? EpicFor(string accountId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accountId);

        return EpicAccounts is not null && EpicAccounts.TryGetValue(accountId, out var tokens)
            ? tokens
            : null;
    }

    public bool HasAnyEpicAccount => EpicAccounts is { Count: > 0 };

    public AppSecrets WithEpic(string accountId, EpicTokens tokens)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accountId);
        ArgumentNullException.ThrowIfNull(tokens);

        var updated = EpicAccounts is null
            ? new Dictionary<string, EpicTokens>(StringComparer.Ordinal)
            : new Dictionary<string, EpicTokens>(EpicAccounts, StringComparer.Ordinal);

        updated[accountId] = tokens;

        return this with { EpicAccounts = updated };
    }

    public AppSecrets WithoutEpic(string accountId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accountId);

        if (EpicAccounts is null) return this;

        var updated = new Dictionary<string, EpicTokens>(EpicAccounts, StringComparer.Ordinal);
        updated.Remove(accountId);

        return this with { EpicAccounts = updated };
    }
}
