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
        Assert.Null(secrets.Epic);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsSteamKey()
    {
        var store = new DpapiSecretStore(SecretsPath);
        store.Save(new AppSecrets("ABC123", null));

        Assert.Equal("ABC123", store.Load().SteamApiKey);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsEpicTokens()
    {
        var expiry = DateTimeOffset.UtcNow.AddHours(8);
        var store = new DpapiSecretStore(SecretsPath);
        store.Save(new AppSecrets(null, new EpicTokens("access", "refresh", expiry)));

        var epic = store.Load().Epic;

        Assert.NotNull(epic);
        Assert.Equal("access", epic.AccessToken);
        Assert.Equal("refresh", epic.RefreshToken);
        Assert.Equal(expiry.ToUnixTimeSeconds(), epic.ExpiresAt.ToUnixTimeSeconds());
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
