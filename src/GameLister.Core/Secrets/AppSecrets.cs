namespace GameLister.Core.Secrets;

/// <summary>
/// Epic OAuth tokens. The refresh token grants access to the Epic account, so this
/// type is never persisted in plaintext — see <see cref="DpapiSecretStore"/>.
/// </summary>
public sealed record EpicTokens(string AccessToken, string RefreshToken, DateTimeOffset ExpiresAt)
{
    public bool IsExpired => DateTimeOffset.UtcNow >= ExpiresAt;
}

public sealed record AppSecrets(string? SteamApiKey, EpicTokens? Epic)
{
    public static AppSecrets Empty { get; } = new(null, null);
}
