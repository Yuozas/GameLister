namespace GameLister.App;

/// <summary>
/// Logs every HTTP request and response, with credentials redacted.
/// </summary>
/// <remarks>
/// Sits in the <see cref="HttpClient"/> pipeline rather than inside each API client, so
/// the Steam and Epic clients need no diagnostic code at all and cannot forget to redact.
/// Everything on its way out goes through <see cref="Diagnostics.Redact"/>, because the
/// requests worth diagnosing are exactly the ones carrying tokens.
/// </remarks>
public sealed class DiagnosticHandler(Action<string> log) : DelegatingHandler
{
    private const int MaxBodyLength = 2000;

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        log($"--> {request.Method} {Diagnostics.Redact(request.RequestUri?.ToString())}");

        foreach (var header in request.Headers)
            log($"    {Diagnostics.Redact($"{header.Key}: {string.Join(", ", header.Value)}")}");

        if (request.Content is not null)
        {
            var requestBody = await request.Content
                .ReadAsStringAsync(cancellationToken)
                .ConfigureAwait(false);

            log($"    body: {Truncate(Diagnostics.Redact(requestBody))}");
        }

        var response = await base
            .SendAsync(request, cancellationToken)
            .ConfigureAwait(false);

        log($"<-- {(int)response.StatusCode} {response.ReasonPhrase}");

        var responseBody = await response.Content
            .ReadAsStringAsync(cancellationToken)
            .ConfigureAwait(false);

        log($"    body: {Truncate(Diagnostics.Redact(responseBody))}");

        return response;
    }

    private static string Truncate(string text) =>
        text.Length <= MaxBodyLength ? text : text[..MaxBodyLength] + "... (truncated)";
}
