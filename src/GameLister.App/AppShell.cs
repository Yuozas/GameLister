using GameLister.App.Screens;
using GameLister.Core.Secrets;
using GameLister.Core.Sources;
using Spectre.Console;

namespace GameLister.App;

/// <summary>
/// The main menu loop and the single exception boundary for the whole app.
/// </summary>
/// <remarks>
/// v2.1 wrapped every command in its own blanket <c>catch { }</c>, discarding the real
/// cause exactly where it was most useful. Here one place catches, the message is always
/// shown, and <c>--verbose</c> adds the full exception.
/// Note also what is absent: <c>Console.Clear()</c>. v2.1 used it as control flow, and
/// because success was misreported as an error it fired once per saved game.
/// </remarks>
/// <param name="sourceFactory">
/// Re-evaluated per fetch so that saving an API key in Settings takes effect without
/// restarting the app.
/// </param>
public sealed class AppShell(
    IAnsiConsole console,
    LibrarySession session,
    ISecretStore secrets,
    Func<IReadOnlyList<IGameSource>> sourceFactory,
    Func<EpicLoginScreen> epicLoginFactory,
    AppOptions options)
{
    private const string Search = "Search all games";
    private const string Accounts = "Browse accounts";
    private const string Fetch = "Fetch / refresh games";
    private const string Import = "Import from previous version";
    private const string Settings = "Settings";
    private const string Quit = "Quit";

    public async Task RunAsync()
    {
        while (true)
        {
            console.WriteLine();
            console.MarkupLine(
                $"[grey]{session.Current.Accounts.Count} account(s) - " +
                $"{session.TotalGames} game(s)[/]");

            var choice = console.Prompt(new SelectionPrompt<string>()
                .Title("What would you like to do?")
                .AddChoices(Search, Accounts, Fetch, Import, Settings, Quit));

            if (choice == Quit) return;

            try
            {
                await RunScreenAsync(choice).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                console.MarkupLine($"[red]{Markup.Escape(exception.Message)}[/]");

                if (options.Verbose)
                    console.WriteException(exception, ExceptionFormats.ShortenPaths);
                else
                    console.MarkupLine("[grey]Run with --verbose for the full error.[/]");
            }
        }
    }

    private Task RunScreenAsync(string choice) => choice switch
    {
        Search => new SearchScreen(console, session).RunAsync(),
        Accounts => new AccountsScreen(console, session, secrets, epicLoginFactory).RunAsync(),
        Fetch => new FetchScreen(console, session, sourceFactory()).RunAsync(),
        Import => new ImportScreen(console, session).RunAsync(),
        Settings => new SettingsScreen(console, secrets).RunAsync(),
        _ => Task.CompletedTask,
    };
}
