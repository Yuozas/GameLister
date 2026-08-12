namespace GameLister.App;

/// <param name="Verbose">
/// When set, the exception boundary prints full stack traces instead of just the message.
/// </param>
public sealed record AppOptions(bool Verbose)
{
    public static AppOptions Parse(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        var verbose = args.Any(a =>
            string.Equals(a, "--verbose", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(a, "-v", StringComparison.OrdinalIgnoreCase));

        return new AppOptions(verbose);
    }
}
