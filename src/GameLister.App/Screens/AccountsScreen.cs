using GameLister.App.Rendering;
using GameLister.Core.Model;
using GameLister.Core.Results;
using GameLister.Sources.Steam;
using Spectre.Console;

namespace GameLister.App.Screens;

public sealed class AccountsScreen(IAnsiConsole console, LibrarySession session)
{
    private const string AddSteam = "Add a Steam account";
    private const string AddManual = "Add a manual account";
    private const string AddGames = "Add games to an account";
    private const string Remove = "Remove an account";
    private const string Back = "Back";
    private const string Cancel = "Cancel";

    public Task RunAsync()
    {
        while (true)
        {
            console.WriteLine();
            AccountTable.Render(console, session.Current);
            console.WriteLine();

            var choice = console.Prompt(new SelectionPrompt<string>()
                .Title("Accounts")
                .AddChoices(AddSteam, AddManual, AddGames, Remove, Back));

            switch (choice)
            {
                case AddSteam:
                    AddSteamAccount();
                    break;

                case AddManual:
                    AddManualAccount();
                    break;

                case AddGames:
                    AddGamesToAccount();
                    break;

                case Remove:
                    RemoveAccount();
                    break;

                default:
                    return Task.CompletedTask;
            }
        }
    }

    private void AddSteamAccount()
    {
        var name = console.Prompt(new TextPrompt<string>("Steam account name:").AllowEmpty());
        if (string.IsNullOrWhiteSpace(name)) return;

        // Validated here rather than mid-fetch: v2.1 called long.Parse during the fetch
        // and let a blanket catch turn a typo into "unhandled exception".
        var id = console.Prompt(
            new TextPrompt<string>("SteamID64 [grey](17 digits, empty cancels)[/]:")
                .AllowEmpty()
                .Validate(value => string.IsNullOrWhiteSpace(value) || SteamId.IsValid(value)
                    ? ValidationResult.Success()
                    : ValidationResult.Error("[red]A SteamID64 is exactly 17 digits.[/]")));

        if (string.IsNullOrWhiteSpace(id)) return;

        Report(
            session.AddAccount(Platform.Steam, id, name),
            $"Added Steam account '{name.Trim()}'.");
    }

    private void AddManualAccount()
    {
        var name = console.Prompt(new TextPrompt<string>("Account name:").AllowEmpty());
        if (string.IsNullOrWhiteSpace(name)) return;

        Report(session.AddManualAccount(name), $"Added '{name.Trim()}'.");
    }

    private void AddGamesToAccount()
    {
        var target = PickAccount("Add games to which account?");
        if (target is null) return;

        console.MarkupLine("[grey]Enter game names, one per line. Blank line finishes.[/]");

        var names = new List<string>();
        while (true)
        {
            var line = console.Prompt(new TextPrompt<string>(">").AllowEmpty());
            if (string.IsNullOrWhiteSpace(line)) break;

            names.Add(line.Trim());
        }

        if (names.Count == 0) return;

        // Bulk entry — the single item on the v2.1 Todo.md, which asked for saving
        // multiple games without walking the command list again each time.
        var games = target.Games
            .Concat(names.Select(n => new Game(n)))
            .DistinctBy(g => g.PlatformId ?? g.Name.ToLowerInvariant())
            .ToArray();

        var added = games.Length - target.Games.Count;

        Report(
            session.ReplaceGames(target.Account.Platform, target.Account.Id, games),
            $"Added {added} game(s) to '{target.Account.Name}'.");
    }

    private void RemoveAccount()
    {
        var target = PickAccount("Remove which account?");
        if (target is null) return;

        var confirmed = console.Confirm(
            $"Remove '{Markup.Escape(target.Account.Name)}' and its {target.Games.Count} game(s)?",
            defaultValue: false);

        if (!confirmed) return;

        Report(
            session.RemoveAccount(target.Account.Platform, target.Account.Id),
            $"Removed '{target.Account.Name}'.");
    }

    private AccountLibrary? PickAccount(string title)
    {
        if (session.Current.Accounts.Count == 0)
        {
            console.MarkupLine("[yellow]No accounts yet.[/]");
            return null;
        }

        // Label by platform and name so two accounts sharing a name stay distinguishable.
        var labels = session.Current.Accounts
            .Select(a => $"{a.Account.Platform} - {a.Account.Name}")
            .ToList();

        labels.Add(Cancel);

        var picked = console.Prompt(new SelectionPrompt<string>().Title(title).AddChoices(labels));
        if (picked == Cancel) return null;

        return session.Current.Accounts[labels.IndexOf(picked)];
    }

    private void Report(Result result, string successMessage)
    {
        if (result.IsSuccess)
            console.MarkupLine($"[green]{Markup.Escape(successMessage)}[/]");
        else
            console.MarkupLine($"[red]{Markup.Escape(result.Error!)}[/]");
    }
}
