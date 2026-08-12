using System.Net;
using GameLister.Core.Model;
using GameLister.Core.Secrets;
using GameLister.Sources.Epic;
using GameLister.Tests.App;

namespace GameLister.Tests.Sources;

public class EpicGameSourceTests
{
    private const string AccountId = "fake0account0id0000000000000000";

    private static Account EpicAccount() => new(Platform.Epic, AccountId, "yuozas");

    private static EpicTokens Valid()
        => new("GOOD_ACCESS", "GOOD_REFRESH", DateTimeOffset.UtcNow.AddHours(8));

    private static EpicTokens Expired()
        => new("OLD_ACCESS", "GOOD_REFRESH", DateTimeOffset.UtcNow.AddHours(-1));

    private static EpicGameSource Source(
        HttpMessageHandler libraryHandler,
        ISecretStore secrets,
        HttpMessageHandler? authHandler = null)
        => new(
            new EpicAuthClient(new HttpClient(
                authHandler ?? StubHttpMessageHandler.FromFixture("epic-token.json"))),
            new EpicLibraryClient(new HttpClient(libraryHandler)),
            secrets);

    private static SequencedHttpMessageHandler LibraryHandler() => new(
        StubHttpMessageHandler.ReadFixture("epic-library-page1.json"),
        StubHttpMessageHandler.ReadFixture("epic-library-page2.json"),
        StubHttpMessageHandler.ReadFixture("epic-catalog-bulk.json"));

    [Fact]
    public void Platform_IsEpic()
        => Assert.Equal(
            Platform.Epic,
            Source(LibraryHandler(), new InMemorySecretStore()).Platform);

    [Fact]
    public async Task Fetch_NoStoredTokens_TellsUserToAuthenticate()
    {
        var source = Source(LibraryHandler(), new InMemorySecretStore());

        var exception = await Assert.ThrowsAsync<EpicAuthException>(
            () => source.FetchOwnedGamesAsync(EpicAccount(), CancellationToken.None));

        Assert.Contains("not signed in", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Fetch_ValidToken_ReturnsGamesWithoutRefreshing()
    {
        var secrets = new InMemorySecretStore();
        secrets.Save(AppSecrets.Empty.WithEpic(AccountId, Valid()));

        var authHandler = StubHttpMessageHandler.FromFixture("epic-token.json");
        var source = Source(LibraryHandler(), secrets, authHandler);

        var result = await source.FetchOwnedGamesAsync(EpicAccount(), CancellationToken.None);

        Assert.Equal(2, result.Games.Count);
        Assert.Equal(0, authHandler.CallCount);
    }

    [Fact]
    public async Task Fetch_ExpiredToken_RefreshesAndPersistsTheNewTokens()
    {
        var secrets = new InMemorySecretStore();
        secrets.Save(AppSecrets.Empty.WithEpic(AccountId, Expired()));

        var authHandler = StubHttpMessageHandler.FromFixture("epic-token.json");
        var source = Source(LibraryHandler(), secrets, authHandler);

        await source.FetchOwnedGamesAsync(EpicAccount(), CancellationToken.None);

        Assert.Equal(1, authHandler.CallCount);
        Assert.Equal("FAKE_ACCESS_TOKEN", secrets.Load().EpicFor(AccountId)!.AccessToken);
    }

    [Fact]
    public async Task Fetch_RefreshRejected_SaysToLogInAgain()
    {
        var secrets = new InMemorySecretStore();
        secrets.Save(AppSecrets.Empty.WithEpic(AccountId, Expired()));

        var authHandler = new StubHttpMessageHandler(
            HttpStatusCode.BadRequest,
            StubHttpMessageHandler.ReadFixture("epic-token-error.json"));

        var source = Source(LibraryHandler(), secrets, authHandler);

        var exception = await Assert.ThrowsAsync<EpicAuthException>(
            () => source.FetchOwnedGamesAsync(EpicAccount(), CancellationToken.None));

        Assert.Contains("log in again", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Fetch_KeepsCatalogItemIdSoRefetchesDoNotDuplicate()
    {
        var secrets = new InMemorySecretStore();
        secrets.Save(AppSecrets.Empty.WithEpic(AccountId, Valid()));

        var result = await Source(LibraryHandler(), secrets)
            .FetchOwnedGamesAsync(EpicAccount(), CancellationToken.None);

        Assert.All(result.Games, g => Assert.NotNull(g.PlatformId));
    }

    [Fact]
    public async Task Fetch_EmptyLibrary_WarnsRatherThanSilentlySucceeding()
    {
        var secrets = new InMemorySecretStore();
        secrets.Save(AppSecrets.Empty.WithEpic(AccountId, Valid()));

        var handler = new SequencedHttpMessageHandler("""{"responseMetadata":{},"records":[]}""");

        var result = await Source(handler, secrets)
            .FetchOwnedGamesAsync(EpicAccount(), CancellationToken.None);

        Assert.Empty(result.Games);
        Assert.NotNull(result.Warning);
    }
}
