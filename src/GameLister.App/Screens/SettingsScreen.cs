using GameLister.Core.Secrets;
using Spectre.Console;

namespace GameLister.App.Screens;

public sealed class SettingsScreen(IAnsiConsole console, ISecretStore secrets)
{
    public Task RunAsync()
    {
        var current = secrets.Load();

        console.WriteLine();
        console.MarkupLine(current.SteamApiKey is null
            ? "[yellow]No Steam API key saved.[/]"
            : "[green]Steam API key is saved.[/] [grey](encrypted at rest)[/]");

        console.MarkupLine("[grey]Get one free at https://steamcommunity.com/dev/apikey[/]");
        console.WriteLine();

        var key = console.Prompt(
            new TextPrompt<string>("Steam API key [grey](empty leaves it unchanged)[/]:")
                .AllowEmpty()
                .Secret());

        if (string.IsNullOrWhiteSpace(key)) return Task.CompletedTask;

        secrets.Save(current with { SteamApiKey = key.Trim() });
        console.MarkupLine("[green]Saved.[/]");

        return Task.CompletedTask;
    }
}
