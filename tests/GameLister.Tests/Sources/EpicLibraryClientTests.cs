using System.Net;
using GameLister.Core.Model;
using GameLister.Core.Sources;
using GameLister.Sources.Epic;

namespace GameLister.Tests.Sources;

public class EpicLibraryClientTests
{
    private static SequencedHttpMessageHandler FullFlowHandler() => new(
        StubHttpMessageHandler.ReadFixture("epic-library-page1.json"),
        StubHttpMessageHandler.ReadFixture("epic-library-page2.json"),
        StubHttpMessageHandler.ReadFixture("epic-catalog-bulk.json"));

    private static async Task<IReadOnlyList<Game>> FetchAsync(HttpMessageHandler handler)
        => await new EpicLibraryClient(new HttpClient(handler))
            .GetOwnedGamesAsync("TOKEN", CancellationToken.None);

    [Fact]
    public async Task GetOwnedGames_FollowsCursorAcrossPages()
    {
        var handler = FullFlowHandler();

        await FetchAsync(handler);

        // Two library pages plus one catalog lookup.
        Assert.Equal(3, handler.CallCount);
        Assert.Contains(handler.RequestUris, u => u.Query.Contains("cursor=CURSOR2", StringComparison.Ordinal));
    }

    [Fact]
    public async Task GetOwnedGames_ResolvesTitlesFromCatalog()
    {
        var games = await FetchAsync(FullFlowHandler());

        Assert.Contains(games, g => g.Name == "Control");
        Assert.Contains(games, g => g.Name == "Alan Wake 2");
    }

    [Fact]
    public async Task GetOwnedGames_ExcludesDlcAndEngineAssets()
    {
        var games = await FetchAsync(FullFlowHandler());

        Assert.Equal(2, games.Count);
        Assert.DoesNotContain(
            games, g => g.Name.Contains("Expansion Pass", StringComparison.Ordinal));
        Assert.DoesNotContain(
            games, g => g.Name.Contains("Unreal Engine Asset", StringComparison.Ordinal));
    }

    [Fact]
    public async Task GetOwnedGames_KeepsCatalogItemIdAsPlatformId()
    {
        var games = await FetchAsync(FullFlowHandler());

        Assert.Contains(games, g => g.PlatformId == "cat-game-1");
    }

    [Fact]
    public async Task GetOwnedGames_SendsBearerToken()
    {
        var handler = FullFlowHandler();

        await FetchAsync(handler);

        Assert.Equal("bearer", handler.LastRequestAuthScheme, ignoreCase: true);
    }

    [Fact]
    public async Task GetOwnedGames_Unauthorized_ThrowsAuthException()
    {
        var handler = new StubHttpMessageHandler(HttpStatusCode.Unauthorized, "{}");

        var exception = await Assert.ThrowsAsync<EpicAuthException>(() => FetchAsync(handler));

        Assert.Contains("log in again", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetOwnedGames_ServerError_ThrowsWithEpicsBody()
    {
        var handler = new StubHttpMessageHandler(
            HttpStatusCode.InternalServerError, "epic is having a bad day");

        var exception = await Assert.ThrowsAsync<GameSourceException>(() => FetchAsync(handler));

        Assert.Contains("bad day", exception.Message, StringComparison.Ordinal);
        Assert.Contains("500", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetOwnedGames_NeverEndingCursor_StopsAtThePageLimit()
    {
        // A cursor that never clears must not loop forever.
        var handler = new NeverEndingCursorHandler();

        await FetchAsync(handler);

        Assert.True(
            handler.LibraryCallCount <= EpicLibraryClient.MaxPages,
            $"made {handler.LibraryCallCount} library calls, " +
            $"expected at most {EpicLibraryClient.MaxPages}");
    }

    /// <summary>
    /// Always hands back a library page carrying a cursor, and an empty catalog, so the
    /// only thing that can stop the loop is the client's own page cap.
    /// </summary>
    private sealed class NeverEndingCursorHandler : HttpMessageHandler
    {
        public int LibraryCallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var isLibrary = request.RequestUri!.ToString()
                .StartsWith(EpicEndpoints.LibraryItemsUrl, StringComparison.Ordinal);

            if (isLibrary) LibraryCallCount++;

            var body = isLibrary
                ? """{"responseMetadata":{"nextCursor":"ALWAYS"},"records":[{"catalogItemId":"x"}]}"""
                : "{}";

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body),
            });
        }
    }

    [Fact]
    public async Task GetOwnedGames_EmptyLibrary_ReturnsNothingWithoutCallingCatalog()
    {
        var handler = new SequencedHttpMessageHandler("""{"responseMetadata":{},"records":[]}""");

        var games = await FetchAsync(handler);

        Assert.Empty(games);
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task GetOwnedGames_RecordWithNoCatalogEntry_IsSkipped()
    {
        var handler = new SequencedHttpMessageHandler(
            """{"responseMetadata":{},"records":[{"catalogItemId":"missing-1"}]}""",
            "{}");

        Assert.Empty(await FetchAsync(handler));
    }
}
