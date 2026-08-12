using GameLister.Core.Model;
using GameLister.Core.Search;
using Spectre.Console;

namespace GameLister.App.Rendering;

/// <summary>
/// Renders ranked search results, best match first.
/// </summary>
/// <remarks>
/// v2.1 printed every game in the library, worst match first, so the result you wanted
/// was at the very bottom of the scrollback. This shows a capped page and says how many
/// more there were.
/// </remarks>
public static class HitTable
{
    public static void Render(
        IAnsiConsole console,
        IReadOnlyList<SearchHit> hits,
        int totalMatches,
        int totalGames)
    {
        ArgumentNullException.ThrowIfNull(console);
        ArgumentNullException.ThrowIfNull(hits);

        if (hits.Count == 0)
        {
            console.MarkupLine($"[yellow]No games matched.[/] [grey]({totalGames} in library)[/]");
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderColor(Color.Grey)
            .AddColumn("Game")
            .AddColumn("Platform")
            .AddColumn("Account")
            .AddColumn(new TableColumn("Played").RightAligned())
            .AddColumn("Match");

        foreach (var hit in hits)
        {
            table.AddRow(
                Markup.Escape(hit.Game.Name),
                $"[{PlatformColour(hit.Account.Platform)}]{hit.Account.Platform}[/]",
                Markup.Escape(hit.Account.Name),
                $"[grey]{DescribePlaytime(hit.Game.PlaytimeMinutes)}[/]",
                $"[grey]{Describe(hit)}[/]");
        }

        console.Write(table);

        var hidden = totalMatches - hits.Count;
        if (hidden > 0)
            console.MarkupLine($"[grey]...and {hidden} more of {totalMatches} matches.[/]");
    }

    /// <summary>
    /// Null means the platform does not report playtime, which is different from zero.
    /// "never" is worth saying plainly — with a few hundred games it is the interesting case.
    /// </summary>
    private static string DescribePlaytime(int? minutes) => minutes switch
    {
        null => "-",
        0 => "never",
        < 60 => $"{minutes}m",
        < 6000 => $"{minutes / 60.0:0.#}h",
        _ => $"{minutes / 60}h",
    };

    private static string Describe(SearchHit hit) => hit.Kind switch
    {
        MatchKind.Exact => "exact",
        MatchKind.StartsWith => "prefix",
        MatchKind.Contains => "contains",
        MatchKind.AllWords => "all words",
        MatchKind.Acronym => "initials",
        MatchKind.Subsequence => "abbrev",
        _ => $"~{hit.Similarity:P0}",
    };

    private static string PlatformColour(Platform platform) => platform switch
    {
        Platform.Steam => "blue",
        Platform.Epic => "magenta",
        _ => "grey",
    };
}
