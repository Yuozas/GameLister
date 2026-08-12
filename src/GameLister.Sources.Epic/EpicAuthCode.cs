using System.Text.RegularExpressions;

namespace GameLister.Sources.Epic;

/// <summary>
/// Pulls an Epic authorization code out of whatever the user pasted.
/// </summary>
/// <remarks>
/// Epic shows the code inside one unbroken line of JSON, so asking for "just the value of
/// authorizationCode" demands a precise drag-select and reliably goes wrong. Accepting the
/// whole line, the redirect URL, or the bare code removes an entire class of failure that
/// otherwise surfaces as Epic's unhelpful "authorization code was not found".
/// </remarks>
public static partial class EpicAuthCode
{
    /// <summary>Epic authorization codes are 32 hexadecimal characters.</summary>
    private const int CodeLength = 32;

    [GeneratedRegex(@"""?authorizationCode""?\s*[:=]\s*""?([0-9a-fA-F]{32})", RegexOptions.IgnoreCase)]
    private static partial Regex JsonField();

    [GeneratedRegex(@"[?&]code=([0-9a-fA-F]{32})", RegexOptions.IgnoreCase)]
    private static partial Regex UrlParameter();

    [GeneratedRegex(@"\b([0-9a-fA-F]{32})\b")]
    private static partial Regex BareCode();

    /// <summary>
    /// Returns the code, or null when the input contains nothing that looks like one.
    /// </summary>
    public static string? Extract(string? pasted)
    {
        if (string.IsNullOrWhiteSpace(pasted)) return null;

        var trimmed = pasted.Trim().Trim('"');

        // Most specific first: an explicit field beats a URL parameter, which beats any
        // stray 32-character hex run that happens to be somewhere in the text.
        foreach (var pattern in new[] { JsonField(), UrlParameter(), BareCode() })
        {
            var match = pattern.Match(trimmed);
            if (match.Success) return match.Groups[1].Value;
        }

        return null;
    }

    public static bool LooksValid(string? code) =>
        code is { Length: CodeLength } && code.All(Uri.IsHexDigit);
}
