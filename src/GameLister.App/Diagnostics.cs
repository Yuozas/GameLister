using System.Text.RegularExpressions;

namespace GameLister.App;

/// <summary>
/// Redacts credentials out of text destined for the screen or a log.
/// </summary>
/// <remarks>
/// Exists because <c>--diagnose</c> is most useful for exactly the requests that carry
/// tokens. A diagnostic mode that leaks an Epic refresh token would be worse than having
/// no diagnostic mode at all, so redaction is applied centrally rather than remembered
/// at each call site.
/// </remarks>
public static partial class Diagnostics
{
    private const string Redacted = "***";

    [GeneratedRegex(
        @"(""?(?:access_token|refresh_token|authorizationCode|code|key)""?\s*[:=]\s*""?)([^""&,\s}]+)",
        RegexOptions.IgnoreCase)]
    private static partial Regex TokenAssignment();

    [GeneratedRegex(@"(Authorization:\s*\w+\s+)(\S+)", RegexOptions.IgnoreCase)]
    private static partial Regex AuthorizationHeader();

    public static string Redact(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        var redacted = TokenAssignment().Replace(text, $"$1{Redacted}");

        return AuthorizationHeader().Replace(redacted, $"$1{Redacted}");
    }
}
