using System.Net;
using GameLister.Core.Model;
using GameLister.Sources.Steam;

namespace GameLister.Tests.Sources;

public class SteamIdTests
{
    [Theory]
    [InlineData("76561190000000001")]
    [InlineData("76561190000000002")]
    public void IsValid_AcceptsSteamId64(string id) => Assert.True(SteamId.IsValid(id));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-a-number")]
    [InlineData("123")]
    [InlineData("765611900000000019999")]
    public void IsValid_RejectsGarbage(string id) => Assert.False(SteamId.IsValid(id));
}

public class SteamGameSourceTests
{
    private static Account TestAccount(string id = "76561190000000001")
        => new(Platform.Steam, id, "tester");

    private static SteamGameSource Source(StubHttpMessageHandler handler)
        => new(new HttpClient(handler), "FAKEKEY");

    [Fact]
    public void Platform_IsSteam()
        => Assert.Equal(
            Platform.Steam,
            Source(StubHttpMessageHandler.FromFixture("steam-private-profile.json")).Platform);

    [Fact]
    public async Task Fetch_ReturnsGamesWithAppIds()
    {
        var source = Source(StubHttpMessageHandler.FromFixture("steam-owned-games.json"));

        var result = await source.FetchOwnedGamesAsync(TestAccount(), CancellationToken.None);

        Assert.Equal(3, result.Games.Count);
        Assert.Null(result.Warning);
        Assert.Equal("Terraria", result.Games[0].Name);
        Assert.Equal("100001", result.Games[0].PlatformId);
    }

    [Fact]
    public async Task Fetch_CapturesPlaytime()
    {
        // v2.1 parsed playtime_forever and then discarded it.
        var source = Source(StubHttpMessageHandler.FromFixture("steam-owned-games.json"));

        var result = await source.FetchOwnedGamesAsync(TestAccount(), CancellationToken.None);

        Assert.Equal(500, result.Games[0].PlaytimeMinutes);
        Assert.Equal(0, result.Games[2].PlaytimeMinutes);
        Assert.True(result.Games[2].NeverPlayed);
    }

    [Fact]
    public async Task Fetch_SendsKeyAndSteamIdInUrl()
    {
        var handler = StubHttpMessageHandler.FromFixture("steam-owned-games.json");

        await Source(handler).FetchOwnedGamesAsync(TestAccount(), CancellationToken.None);

        var url = handler.LastRequestUri!.ToString();
        Assert.Contains("key=FAKEKEY", url, StringComparison.Ordinal);
        Assert.Contains("steamid=76561190000000001", url, StringComparison.Ordinal);
        Assert.Contains("include_appinfo=1", url, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Fetch_PrivateProfile_WarnsInsteadOfSilentZero()
    {
        var source = Source(StubHttpMessageHandler.FromFixture("steam-private-profile.json"));

        var result = await source.FetchOwnedGamesAsync(TestAccount(), CancellationToken.None);

        Assert.Empty(result.Games);
        Assert.NotNull(result.Warning);
        Assert.Contains("private", result.Warning, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Fetch_Forbidden_ThrowsWithSteamsOwnMessage()
    {
        var source = Source(new StubHttpMessageHandler(
            HttpStatusCode.Forbidden, "Access is denied. Check your API key."));

        var exception = await Assert.ThrowsAsync<SteamApiException>(
            () => source.FetchOwnedGamesAsync(TestAccount(), CancellationToken.None));

        // v2.1 used GetStreamAsync, which discarded the body entirely.
        Assert.Contains("Access is denied", exception.Message, StringComparison.Ordinal);
        Assert.Contains("403", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Fetch_MalformedSteamId_ThrowsBeforeAnyRequest()
    {
        var handler = StubHttpMessageHandler.FromFixture("steam-owned-games.json");

        await Assert.ThrowsAsync<SteamApiException>(
            () => Source(handler).FetchOwnedGamesAsync(
                TestAccount("not-a-number"), CancellationToken.None));

        // v2.1 called long.Parse mid-fetch and let the blanket catch swallow it.
        Assert.Null(handler.LastRequestUri);
    }

    [Fact]
    public async Task Fetch_GarbageJson_ThrowsTypedException()
    {
        var source = Source(new StubHttpMessageHandler(HttpStatusCode.OK, "not json at all"));

        await Assert.ThrowsAsync<SteamApiException>(
            () => source.FetchOwnedGamesAsync(TestAccount(), CancellationToken.None));
    }
}
