using System.Runtime.Versioning;
using System.Text;
using GameLister.Core.Secrets;

namespace GameLister.Tests.Secrets;

[SupportedOSPlatform("windows")]
public sealed class DpapiSecretStoreTests : IDisposable
{
    private readonly string _directory =
        Directory.CreateTempSubdirectory("gamelister-secrets").FullName;

    private string SecretsPath => Path.Combine(_directory, "secrets.dat");

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void Load_MissingFile_ReturnsEmptySecrets()
    {
        var store = new DpapiSecretStore(SecretsPath);
        var secrets = store.Load();
        Assert.Null(secrets.SteamApiKey);
        Assert.False(secrets.HasAnyEpicAccount);
    }

    [Fact]
    public void WithEpic_AddsTokensForAnAccount()
    {
        var tokens = new EpicTokens("a", "r", DateTimeOffset.UtcNow.AddHours(8));
        var secrets = AppSecrets.Empty.WithEpic("acct-1", tokens);

        Assert.Equal("a", secrets.EpicFor("acct-1")!.AccessToken);
        Assert.Null(secrets.EpicFor("acct-2"));
    }

    [Fact]
    public void WithEpic_ReplacesTokensForTheSameAccount()
    {
        var secrets = AppSecrets.Empty
            .WithEpic("acct-1", new EpicTokens("old", "r", DateTimeOffset.UtcNow))
            .WithEpic("acct-1", new EpicTokens("new", "r", DateTimeOffset.UtcNow));

        Assert.Single(secrets.EpicAccounts!);
        Assert.Equal("new", secrets.EpicFor("acct-1")!.AccessToken);
    }

    [Fact]
    public void WithoutEpic_RemovesTokens()
    {
        var secrets = AppSecrets.Empty
            .WithEpic("acct-1", new EpicTokens("a", "r", DateTimeOffset.UtcNow))
            .WithoutEpic("acct-1");

        Assert.Null(secrets.EpicFor("acct-1"));
    }

    [Fact]
    public void IsExpired_TreatsImminentExpiryAsExpired()
    {
        // Expiring in one minute is expired for our purposes: a fetch would race it.
        var almost = new EpicTokens("a", "r", DateTimeOffset.UtcNow.AddMinutes(1));
        var fine = new EpicTokens("a", "r", DateTimeOffset.UtcNow.AddHours(1));

        Assert.True(almost.IsExpired);
        Assert.False(fine.IsExpired);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsSteamKey()
    {
        var store = new DpapiSecretStore(SecretsPath);
        store.Save(new AppSecrets("ABC123", null));

        Assert.Equal("ABC123", store.Load().SteamApiKey);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsMultipleEpicAccounts()
    {
        var expiry = DateTimeOffset.UtcNow.AddHours(8);
        var store = new DpapiSecretStore(SecretsPath);

        store.Save(AppSecrets.Empty
            .WithEpic("acct-1", new EpicTokens("a1", "r1", expiry))
            .WithEpic("acct-2", new EpicTokens("a2", "r2", expiry)));

        var loaded = store.Load();

        Assert.Equal("a1", loaded.EpicFor("acct-1")!.AccessToken);
        Assert.Equal("r1", loaded.EpicFor("acct-1")!.RefreshToken);
        Assert.Equal("a2", loaded.EpicFor("acct-2")!.AccessToken);
        Assert.Equal(
            expiry.ToUnixTimeSeconds(),
            loaded.EpicFor("acct-1")!.ExpiresAt.ToUnixTimeSeconds());
    }

    [Fact]
    public void SavedFile_DoesNotContainRefreshTokenInPlaintext()
    {
        var store = new DpapiSecretStore(SecretsPath);

        store.Save(AppSecrets.Empty.WithEpic(
            "acct-1",
            new EpicTokens("access", "SECRETREFRESHTOKEN", DateTimeOffset.UtcNow.AddHours(8))));

        var asText = Encoding.UTF8.GetString(File.ReadAllBytes(SecretsPath));

        Assert.DoesNotContain("SECRETREFRESHTOKEN", asText, StringComparison.Ordinal);
    }

    [Fact]
    public void SavedFile_DoesNotContainPlaintext()
    {
        var store = new DpapiSecretStore(SecretsPath);
        store.Save(new AppSecrets("SUPERSECRETKEY", null));

        var raw = File.ReadAllBytes(SecretsPath);
        var asText = Encoding.UTF8.GetString(raw);

        Assert.DoesNotContain("SUPERSECRETKEY", asText, StringComparison.Ordinal);
    }
}
