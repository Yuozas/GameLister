using System.Globalization;
using GameLister.Core.Model;
using GameLister.Core.Sources;
using Spectre.Console;

namespace GameLister.App.Screens;

public sealed class FetchScreen(
    IAnsiConsole console,
    LibrarySession session,
    IReadOnlyList<IGameSource> sources)
{
    public async Task RunAsync()
    {
        if (sources.Count == 0)
        {
            console.MarkupLine(
                "[yellow]No sources are configured.[/] " +
                "[grey]Add a Steam API key under Settings first.[/]");
            return;
        }

        var fetchable = session.Current.Accounts
            .Count(a => sources.Any(s => s.Platform == a.Account.Platform));

        if (fetchable == 0)
        {
            console.MarkupLine("[yellow]No accounts to fetch for.[/]");
            return;
        }

        IReadOnlyList<FetchOutcome> outcomes = [];

        await console.Status()
            .Spinner(Spinner.Known.Dots)
            .StartAsync($"Fetching {fetchable} account(s)...", async ctx =>
            {
                var done = 0;
                var progress = new Progress<Account>(account =>
                {
                    done++;
                    ctx.Status($"Fetched {done}/{fetchable} - {Markup.Escape(account.Name)}");
                });

                outcomes = await FetchService.FetchAllAsync(
                    session, sources, progress, CancellationToken.None);
            });

        Report(outcomes);
    }

    private void Report(IReadOnlyList<FetchOutcome> outcomes)
    {
        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderColor(Color.Grey)
            .AddColumn("Account")
            .AddColumn("Platform")
            .AddColumn(new TableColumn("Added").RightAligned())
            .AddColumn(new TableColumn("Total").RightAligned())
            .AddColumn("Result");

        foreach (var outcome in outcomes)
        {
            var status = outcome.Error is not null
                ? $"[red]{Markup.Escape(outcome.Error)}[/]"
                : outcome.Warning is not null
                    ? $"[yellow]{Markup.Escape(outcome.Warning)}[/]"
                    : "[green]ok[/]";

            table.AddRow(
                Markup.Escape(outcome.Account.Name),
                outcome.Account.Platform.ToString(),
                outcome.Added.ToString(CultureInfo.InvariantCulture),
                outcome.Total.ToString(CultureInfo.InvariantCulture),
                status);
        }

        console.Write(table);

        var failed = outcomes.Count(o => o.Error is not null);
        if (failed > 0)
        {
            console.MarkupLine(
                $"[grey]{failed} account(s) failed. The rest still refreshed.[/]");
        }
    }
}
