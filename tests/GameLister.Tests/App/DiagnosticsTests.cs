using GameLister.App;

namespace GameLister.Tests.App;

public class DiagnosticsTests
{
    [Fact]
    public void Redact_HidesAccessAndRefreshTokensInJson()
    {
        var json = """{"access_token":"SECRET1","refresh_token":"SECRET2","expires_in":28800}""";

        var redacted = Diagnostics.Redact(json);

        Assert.DoesNotContain("SECRET1", redacted, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET2", redacted, StringComparison.Ordinal);
        Assert.Contains("28800", redacted, StringComparison.Ordinal);
    }

    [Fact]
    public void Redact_HidesFormEncodedTokens()
    {
        var form = "grant_type=refresh_token&refresh_token=SECRET&token_type=eg1";

        var redacted = Diagnostics.Redact(form);

        Assert.DoesNotContain("SECRET", redacted, StringComparison.Ordinal);
        Assert.Contains("grant_type=refresh_token", redacted, StringComparison.Ordinal);
    }

    [Fact]
    public void Redact_HidesAuthorizationHeaders()
    {
        var redacted = Diagnostics.Redact("Authorization: bearer abc123xyz");

        Assert.DoesNotContain("abc123xyz", redacted, StringComparison.Ordinal);
    }

    [Fact]
    public void Redact_HidesSteamApiKeyInUrls()
    {
        var redacted = Diagnostics.Redact(
            "https://api.steampowered.com/IPlayerService/GetOwnedGames/v1/?key=MYSTEAMKEY&steamid=1");

        Assert.DoesNotContain("MYSTEAMKEY", redacted, StringComparison.Ordinal);
        Assert.Contains("steamid=1", redacted, StringComparison.Ordinal);
    }

    [Fact]
    public void Redact_HidesAuthorizationCode()
    {
        var redacted = Diagnostics.Redact("""{"authorizationCode":"ABC123"}""");

        Assert.DoesNotContain("ABC123", redacted, StringComparison.Ordinal);
    }

    [Fact]
    public void Redact_LeavesOrdinaryTextAlone()
    {
        const string text = "Fetched 236 games for 5 accounts.";

        Assert.Equal(text, Diagnostics.Redact(text));
    }

    [Fact]
    public void Redact_HandlesNullAndEmpty()
    {
        Assert.Equal(string.Empty, Diagnostics.Redact(null));
        Assert.Equal(string.Empty, Diagnostics.Redact(""));
    }
}
