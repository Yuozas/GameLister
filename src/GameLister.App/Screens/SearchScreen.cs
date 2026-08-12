using GameLister.App.Rendering;
using GameLister.Core.Search;
using Spectre.Console;

namespace GameLister.App.Screens;

public sealed class SearchScreen(IAnsiConsole console, LibrarySession session)
{
    public Task RunAsync()
    {
        console.WriteLine();
        console.MarkupLine("[grey]Type a game name. Empty input returns to the menu.[/]");

        while (true)
        {
            var query = console.Prompt(new TextPrompt<string>("[green]Search[/]:").AllowEmpty());

            if (string.IsNullOrWhiteSpace(query)) return Task.CompletedTask;

            // Search uncapped to learn the true match count, then show a capped page.
            // The library is a few hundred games, so this costs nothing measurable.
            var all = session.Search(query, int.MaxValue);
            var page = all.Take(GameSearch.DefaultLimit).ToArray();

            console.WriteLine();
            HitTable.Render(console, page, all.Count, session.TotalGames);
            console.WriteLine();
        }
    }
}
