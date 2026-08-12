using Spectre.Console;

namespace GameLister.App;

/// <summary>
/// Offers to import a v2.1 library sitting beside the executable, on first run.
/// </summary>
/// <remarks>
/// Asks rather than importing silently: the import renames the source files to
/// <c>*.migrated</c>, and doing that to someone's only copy without telling them is
/// not a decision this app gets to make on its own.
/// </remarks>
public static class FirstRunImport
{
    private static readonly string[] LegacyFileNames =
    [
        "SteamGamesOwned.hahaha69joke",
        "GamesOwned.haha69joke",
    ];

    public static bool LegacyDataExistsIn(string folder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);

        return Directory.Exists(folder)
            && LegacyFileNames.Any(name => File.Exists(Path.Combine(folder, name)));
    }

    /// <summary>
    /// Returns true when an import ran and succeeded.
    /// </summary>
    public static bool Offer(IAnsiConsole console, LibrarySession session, string folder)
    {
        ArgumentNullException.ThrowIfNull(console);
        ArgumentNullException.ThrowIfNull(session);

        // Only relevant when there is nothing to lose by importing.
        if (session.Current.Accounts.Count > 0) return false;
        if (!LegacyDataExistsIn(folder)) return false;

        console.WriteLine();
        console.MarkupLine("[yellow]Found a library from a previous version next to this app.[/]");

        if (!console.Confirm("Import it now?"))
        {
            console.MarkupLine(
                "[grey]Skipped. You can still do this later from the menu.[/]");
            return false;
        }

        var result = session.ImportFrom(folder);

        if (!result.IsSuccess)
        {
            console.MarkupLine($"[red]{Markup.Escape(result.Error!)}[/]");
            return false;
        }

        console.MarkupLine(
            $"[green]Imported {session.Current.Accounts.Count} account(s) and " +
            $"{session.TotalGames} game(s).[/]");

        return true;
    }
}
