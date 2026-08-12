using GameLister.Sources.Epic;

namespace GameLister.Tests.Sources;

public class EpicAuthCodeTests
{
    // Shape-accurate but fake: 32 hex characters.
    private const string Code = "0123456789abcdef0123456789abcdef";

    [Fact]
    public void Extract_BareCode()
        => Assert.Equal(Code, EpicAuthCode.Extract(Code));

    [Fact]
    public void Extract_TrimsWhitespaceAndQuotes()
        => Assert.Equal(Code, EpicAuthCode.Extract($"  \"{Code}\"  "));

    [Fact]
    public void Extract_FromTheWholeJsonLineEpicShows()
    {
        // This is the actual shape of Epic's redirect page, which is one unbroken line.
        var pasted =
            $$"""
            {"redirectUrl":"https://localhost/launcher/authorized?code={{Code}}","authorizationCode":"{{Code}}","exchangeCode":null,"sid":null}
            """;

        Assert.Equal(Code, EpicAuthCode.Extract(pasted));
    }

    [Fact]
    public void Extract_FromJsonIncludingEpicsWarningText()
    {
        var pasted =
            $$"""
            {"warning":"Do not share this code with any 3rd party service. It allows full access to your Epic account.","redirectUrl":"https://localhost/launcher/authorized?code={{Code}}","authorizationCode":"{{Code}}","exchangeCode":null,"sid":null}
            """;

        Assert.Equal(Code, EpicAuthCode.Extract(pasted));
    }

    [Fact]
    public void Extract_FromARedirectUrl()
        => Assert.Equal(
            Code,
            EpicAuthCode.Extract($"https://localhost/launcher/authorized?code={Code}"));

    [Fact]
    public void Extract_NoCodePresent_ReturnsNull()
    {
        Assert.Null(EpicAuthCode.Extract("no code here"));
        Assert.Null(EpicAuthCode.Extract(""));
        Assert.Null(EpicAuthCode.Extract(null));
    }

    [Fact]
    public void Extract_RejectsWrongLengthHex()
        => Assert.Null(EpicAuthCode.Extract("0123456789abcdef"));

    [Fact]
    public void LooksValid_AcceptsThirtyTwoHexCharacters()
        => Assert.True(EpicAuthCode.LooksValid(Code));

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("0123456789abcdef")]
    [InlineData("0123456789abcdef0123456789abcdeZ")]
    public void LooksValid_RejectsAnythingElse(string? code)
        => Assert.False(EpicAuthCode.LooksValid(code));
}
