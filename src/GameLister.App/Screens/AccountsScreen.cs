using GameLister.App.Rendering;
using GameLister.Core.Model;
using GameLister.Core.Results;
using GameLister.Core.Secrets;
using GameLister.Sources.Steam;
using Spectre.Console;

namespace GameLister.App.Screens;

/// <param name="epicLogin">
/// A factory rather than an instance: the login screen is only constructed when the user
/// actually asks for it, so nothing Epic-related is touched on the common paths.
/// </param>
public sealed class AccountsScreen(
    IAnsiConsole console,
    LibrarySession session,
    ISecretStore secrets,
    Func<EpicLoginScreen> epicLogin)
{
    private const string AddSteam = "Add a Steam account";
    private const string AddEpic = "Add or re-authenticate an Epic account";
    private const string AddManual = "Add a manual account";
    private const string AddGames = "Add games to an account";
    private const string Remove = "Remove an account";
    private const string Back = "Back";
    private const string Cancel = "Cancel";

    public async Task RunAsync()
    {
        while (true)
        {
            console.WriteLine();
            AccountTable.Render(console, session.Current);
            console.WriteLine();

            var choice = console.Prompt(new SelectionPrompt<string>()
                .Title("Accounts")
                .AddChoices(AddSteam, AddEpic, AddManual, AddGames, Remove, Back));

            switch (choice)
            {
                case AddSteam:
                    AddSteamAccount();
                    break;

                case AddEpic:
                    await epicLogin().RunAsync(CancellationToken.None).ConfigureAwait(false);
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
                    return;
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
        var games = GameMerge.Merge(target.Games, [.. names.Select(n => new Game(n))]);
        var added = games.Count - target.Games.Count;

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

        var removed = session.RemoveAccount(target.Account.Platform, target.Account.Id);

        // Drop the stored login too, or a removed Epic account leaves its refresh token
        // — an account credential — sitting on disk forever.
        if (removed.IsSuccess && target.Account.Platform == Platform.Epic)
            secrets.Save(secrets.Load().WithoutEpic(target.Account.Id));

        Report(removed, $"Removed '{target.Account.Name}'.");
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
