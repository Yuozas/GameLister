using System.Net;

namespace GameLister.Tests.Sources;

/// <summary>
/// Returns a canned response and records what it was called with, so HTTP clients are
/// testable without a network and the built request can be asserted.
/// </summary>
internal sealed class StubHttpMessageHandler(HttpStatusCode status, string body)
    : HttpMessageHandler
{
    public Uri? LastRequestUri { get; private set; }

    public string? LastRequestBody { get; private set; }

    public string? LastRequestAuthScheme { get; private set; }

    public string? LastRequestAuthParameter { get; private set; }

    public int CallCount { get; private set; }

    public static StubHttpMessageHandler FromFixture(string fixtureName) =>
        new(HttpStatusCode.OK, ReadFixture(fixtureName));

    public static string ReadFixture(string fixtureName) =>
        File.ReadAllText(Path.Combine("Fixtures", fixtureName));

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        CallCount++;
        LastRequestUri = request.RequestUri;
        LastRequestAuthScheme = request.Headers.Authorization?.Scheme;
        LastRequestAuthParameter = request.Headers.Authorization?.Parameter;

        LastRequestBody = request.Content is null
            ? null
            : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        return new HttpResponseMessage(status)
        {
            Content = new StringContent(body),
        };
    }
}

/// <summary>
/// Returns queued responses in order, so a multi-call flow (page, page, catalog lookup)
/// can be driven end to end. The final response repeats once the queue is drained.
/// </summary>
internal sealed class SequencedHttpMessageHandler(params string[] bodies) : HttpMessageHandler
{
    private int _index;

    public List<Uri> RequestUris { get; } = [];

    public string? LastRequestAuthScheme { get; private set; }

    public int CallCount => RequestUris.Count;

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        RequestUris.Add(request.RequestUri!);
        LastRequestAuthScheme = request.Headers.Authorization?.Scheme;

        var body = bodies[Math.Min(_index, bodies.Length - 1)];
        _index++;

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body),
        });
    }
}
