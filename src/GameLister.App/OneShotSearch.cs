using GameLister.App.Rendering;
using GameLister.Core.Search;
using Spectre.Console;

namespace GameLister.App;

/// <summary>
/// Runs a single search from the command line and exits.
/// </summary>
/// <remarks>
/// This tool answers one question far more often than any other — "which account has
/// this game?" — and going through a menu to ask it costs five keystrokes every time.
/// </remarks>
public static class OneShotSearch
{
    /// <summary>Process exit code: 0 when something matched, 1 when nothing did.</summary>
    public static int Run(IAnsiConsole console, LibrarySession session, string query)
    {
        ArgumentNullException.ThrowIfNull(console);
        ArgumentNullException.ThrowIfNull(session);

        if (session.Current.Accounts.Count == 0)
        {
            console.MarkupLine(
                "[yellow]The library is empty.[/] [grey]Run GameLister with no arguments " +
                "to add accounts.[/]");

            return 1;
        }

        var all = session.Search(query, int.MaxValue);
        var page = all.Take(GameSearch.DefaultLimit).ToArray();

        HitTable.Render(console, page, all.Count, session.TotalGames);

        return page.Length > 0 ? 0 : 1;
    }
}
