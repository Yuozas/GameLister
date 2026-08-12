using System.Net;
using GameLister.Core.Secrets;
using GameLister.Sources.Epic;

namespace GameLister.Tests.Sources;

public class EpicAuthClientTests
{
    private static EpicAuthClient Client(StubHttpMessageHandler handler)
        => new(new HttpClient(handler));

    private static StubHttpMessageHandler ErrorHandler() => new(
        HttpStatusCode.BadRequest, StubHttpMessageHandler.ReadFixture("epic-token-error.json"));

    [Fact]
    public void LoginUrl_PointsAtEpicWithTheLauncherClientId()
    {
        Assert.Contains("epicgames.com", EpicAuthClient.LoginUrl, StringComparison.Ordinal);
        Assert.Contains(
            EpicEndpoints.LauncherClientId, EpicAuthClient.LoginUrl, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Exchange_ReturnsSessionWithTokensAndIdentity()
    {
        var client = Client(StubHttpMessageHandler.FromFixture("epic-token.json"));

        var session = await client.ExchangeAuthorizationCodeAsync("CODE", CancellationToken.None);

        Assert.Equal("fake0account0id0000000000000000", session.AccountId);
        Assert.Equal("fake_display_name", session.DisplayName);
        Assert.Equal("FAKE_ACCESS_TOKEN", session.Tokens.AccessToken);
        Assert.Equal("FAKE_REFRESH_TOKEN", session.Tokens.RefreshToken);
        Assert.False(session.Tokens.IsExpired);
    }

    [Fact]
    public async Task Exchange_SendsBasicAuthAndAuthorizationCodeGrant()
    {
        var handler = StubHttpMessageHandler.FromFixture("epic-token.json");

        await Client(handler).ExchangeAuthorizationCodeAsync("MYCODE", CancellationToken.None);

        Assert.Equal("Basic", handler.LastRequestAuthScheme);
        Assert.Contains(
            "grant_type=authorization_code", handler.LastRequestBody!, StringComparison.Ordinal);
        Assert.Contains("code=MYCODE", handler.LastRequestBody!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Exchange_BadCode_ThrowsWithEpicsOwnMessage()
    {
        var exception = await Assert.ThrowsAsync<EpicAuthException>(
            () => Client(ErrorHandler())
                .ExchangeAuthorizationCodeAsync("BAD", CancellationToken.None));

        Assert.Contains("no longer valid", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Exchange_ErrorMessage_NeverEchoesTheSubmittedCode()
    {
        var exception = await Assert.ThrowsAsync<EpicAuthException>(
            () => Client(ErrorHandler())
                .ExchangeAuthorizationCodeAsync("SUPERSECRETCODE", CancellationToken.None));

        Assert.DoesNotContain("SUPERSECRETCODE", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Refresh_SendsRefreshTokenGrant()
    {
        var handler = StubHttpMessageHandler.FromFixture("epic-token.json");
        var expired = new EpicTokens("old", "MYREFRESH", DateTimeOffset.UtcNow.AddHours(-1));

        await Client(handler).RefreshAsync(expired, CancellationToken.None);

        Assert.Contains(
            "grant_type=refresh_token", handler.LastRequestBody!, StringComparison.Ordinal);
        Assert.Contains("refresh_token=MYREFRESH", handler.LastRequestBody!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Refresh_Rejected_SaysToLogInAgain()
    {
        var exception = await Assert.ThrowsAsync<EpicAuthException>(
            () => Client(ErrorHandler()).RefreshAsync(
                new EpicTokens("a", "r", DateTimeOffset.UtcNow), CancellationToken.None));

        Assert.Contains("log in again", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Refresh_ErrorMessage_NeverEchoesTheRefreshToken()
    {
        var exception = await Assert.ThrowsAsync<EpicAuthException>(
            () => Client(ErrorHandler()).RefreshAsync(
                new EpicTokens("a", "SECRETREFRESH", DateTimeOffset.UtcNow),
                CancellationToken.None));

        Assert.DoesNotContain("SECRETREFRESH", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Exchange_MissingRequiredFields_SaysTheEndpointChanged()
    {
        var handler = new StubHttpMessageHandler(HttpStatusCode.OK, """{"token_type":"bearer"}""");

        var exception = await Assert.ThrowsAsync<EpicAuthException>(
            () => Client(handler).ExchangeAuthorizationCodeAsync("CODE", CancellationToken.None));

        Assert.Contains("missing required fields", exception.Message, StringComparison.Ordinal);
    }
}
