using System.Net;
using System.Net.Http.Headers;
using GameLister.App;

namespace GameLister.Tests.App;

public class DiagnosticHandlerTests
{
    private static (HttpClient Client, List<string> Log) Build(string responseBody = "{}")
    {
        var log = new List<string>();

        var handler = new DiagnosticHandler(log.Add)
        {
            InnerHandler = new FixedResponseHandler(responseBody),
        };

        return (new HttpClient(handler), log);
    }

    [Fact]
    public async Task Logs_RequestMethodAndUrl()
    {
        var (client, log) = Build();

        await client.GetAsync(new Uri("https://example.test/things"), CancellationToken.None);

        Assert.Contains(log, l => l.Contains("GET", StringComparison.Ordinal)
                               && l.Contains("example.test/things", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Logs_ResponseStatusAndBody()
    {
        var (client, log) = Build("""{"ok":true}""");

        await client.GetAsync(new Uri("https://example.test/"), CancellationToken.None);

        Assert.Contains(log, l => l.Contains("200", StringComparison.Ordinal));
        Assert.Contains(log, l => l.Contains("\"ok\":true", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Redacts_AuthorizationHeader()
    {
        var (client, log) = Build();

        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");
        request.Headers.Authorization = new AuthenticationHeaderValue("bearer", "SUPERSECRET");

        await client.SendAsync(request, CancellationToken.None);

        Assert.DoesNotContain(log, l => l.Contains("SUPERSECRET", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Redacts_TokensInTheRequestBody()
    {
        var (client, log) = Build();

        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = "SECRETREFRESH",
        });

        await client.PostAsync(new Uri("https://example.test/token"), content, CancellationToken.None);

        Assert.DoesNotContain(log, l => l.Contains("SECRETREFRESH", StringComparison.Ordinal));
        Assert.Contains(log, l => l.Contains("grant_type", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Redacts_TokensInTheResponseBody()
    {
        var (client, log) = Build("""{"access_token":"LEAKED","expires_in":28800}""");

        await client.GetAsync(new Uri("https://example.test/"), CancellationToken.None);

        Assert.DoesNotContain(log, l => l.Contains("LEAKED", StringComparison.Ordinal));
        Assert.Contains(log, l => l.Contains("28800", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Redacts_SteamKeyInTheUrl()
    {
        var (client, log) = Build();

        await client.GetAsync(
            new Uri("https://api.steampowered.com/x/?key=MYSTEAMKEY&steamid=1"),
            CancellationToken.None);

        Assert.DoesNotContain(log, l => l.Contains("MYSTEAMKEY", StringComparison.Ordinal));
        Assert.Contains(log, l => l.Contains("steamid=1", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Truncates_VeryLongBodies()
    {
        var (client, log) = Build(new string('x', 5000));

        await client.GetAsync(new Uri("https://example.test/"), CancellationToken.None);

        Assert.Contains(log, l => l.Contains("truncated", StringComparison.Ordinal));
    }

    private sealed class FixedResponseHandler(string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body),
            });
    }
}
