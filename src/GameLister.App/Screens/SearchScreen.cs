using GameLister.App.Rendering;
using GameLister.Core.Search;
using Spectre.Console;

namespace GameLister.App.Screens;

public sealed class SearchScreen(IAnsiConsole console, LibrarySession session)
{
    // The way out lives in the prompt itself rather than in a banner printed once.
    // A hint above the results has scrolled off by the time you have read them.
    private const string Prompt = "[green]Search[/] [grey](empty = back to menu)[/]:";

    public Task RunAsync()
    {
        console.WriteLine();

        while (true)
        {
            var query = console.Prompt(new TextPrompt<string>(Prompt).AllowEmpty());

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
