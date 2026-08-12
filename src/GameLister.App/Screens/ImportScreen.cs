using Spectre.Console;

namespace GameLister.App.Screens;

public sealed class ImportScreen(IAnsiConsole console, LibrarySession session)
{
    public Task RunAsync()
    {
        console.WriteLine();
        console.MarkupLine(
            "[grey]Point this at your old GameLister folder - the one containing[/] " +
            "[grey]SteamGamesOwned.hahaha69joke. Importing is safe to repeat: it merges[/] " +
            "[grey]by account and never adds duplicates.[/]");
        console.WriteLine();

        var folder = console.Prompt(new TextPrompt<string>("Folder:").AllowEmpty());
        if (string.IsNullOrWhiteSpace(folder)) return Task.CompletedTask;

        var gamesBefore = session.TotalGames;
        var accountsBefore = session.Current.Accounts.Count;

        var result = session.ImportFrom(folder);

        if (!result.IsSuccess)
        {
            console.MarkupLine($"[red]{Markup.Escape(result.Error!)}[/]");
            return Task.CompletedTask;
        }

        console.MarkupLine(
            $"[green]Imported.[/] [grey]{session.TotalGames - gamesBefore} new game(s), " +
            $"{session.Current.Accounts.Count - accountsBefore} new account(s). " +
            $"Library now holds {session.Current.Accounts.Count} account(s) and " +
            $"{session.TotalGames} game(s).[/]");

        return Task.CompletedTask;
    }
}
