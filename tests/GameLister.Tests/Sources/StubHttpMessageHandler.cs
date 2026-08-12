using System.Net;

namespace GameLister.Tests.Sources;

/// <summary>
/// Returns a canned response and records the URI it was called with, so the Steam client
/// is testable without a network and the built URL can be asserted.
/// </summary>
internal sealed class StubHttpMessageHandler(HttpStatusCode status, string body)
    : HttpMessageHandler
{
    public Uri? LastRequestUri { get; private set; }

    public static StubHttpMessageHandler FromFixture(string fixtureName) =>
        new(HttpStatusCode.OK, File.ReadAllText(Path.Combine("Fixtures", fixtureName)));

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastRequestUri = request.RequestUri;

        return Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent(body),
        });
    }
}
