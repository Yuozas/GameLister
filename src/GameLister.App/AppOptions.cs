namespace GameLister.App;

/// <param name="Verbose">
/// When set, the exception boundary prints full stack traces instead of just the message.
/// </param>
/// <param name="Diagnose">
/// When set, network clients log request URLs and raw response bodies. Credentials are
/// always redacted — see <see cref="Diagnostics"/>.
/// </param>
public sealed record AppOptions(bool Verbose, bool Diagnose)
{
    public static AppOptions Parse(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        return new AppOptions(
            Verbose: HasFlag(args, "--verbose", "-v"),
            Diagnose: HasFlag(args, "--diagnose", "-d"));
    }

    private static bool HasFlag(string[] args, params string[] names) =>
        args.Any(a => names.Any(n => string.Equals(a, n, StringComparison.OrdinalIgnoreCase)));
}
