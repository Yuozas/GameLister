namespace GameLister.App;

/// <param name="Verbose">
/// When set, the exception boundary prints full stack traces instead of just the message.
/// </param>
/// <param name="Diagnose">
/// When set, every HTTP request and response is logged with credentials redacted.
/// </param>
/// <param name="Query">
/// A search term given on the command line. When present the app prints results and
/// exits instead of opening the menu — answering "which account has X?" in one command
/// rather than five keystrokes.
/// </param>
public sealed record AppOptions(bool Verbose, bool Diagnose, string? Query)
{
    public bool IsOneShotSearch => !string.IsNullOrWhiteSpace(Query);

    public static AppOptions Parse(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        // Anything that is not a flag is part of the search term, so both
        // `GameLister elden ring` and `GameLister "elden ring"` work.
        var terms = args
            .Where(a => !a.StartsWith('-'))
            .Select(a => a.Trim())
            .Where(a => a.Length > 0)
            .ToArray();

        var query = terms.Length == 0 ? null : string.Join(' ', terms);

        return new AppOptions(
            Verbose: HasFlag(args, "--verbose", "-v"),
            Diagnose: HasFlag(args, "--diagnose", "-d"),
            Query: query);
    }

    private static bool HasFlag(string[] args, params string[] names) =>
        args.Any(a => names.Any(n => string.Equals(a, n, StringComparison.OrdinalIgnoreCase)));
}
