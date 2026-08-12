using System.Globalization;
using GameLister.Core.Model;
using Spectre.Console;

namespace GameLister.App.Rendering;

public static class AccountTable
{
    public static void Render(IAnsiConsole console, Library library)
    {
        ArgumentNullException.ThrowIfNull(console);
        ArgumentNullException.ThrowIfNull(library);

        if (library.Accounts.Count == 0)
        {
            console.MarkupLine("[yellow]No accounts yet.[/]");
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderColor(Color.Grey)
            .AddColumn("Account")
            .AddColumn("Platform")
            .AddColumn(new TableColumn("Games").RightAligned());

        var ordered = library.Accounts
            .OrderBy(a => a.Account.Platform)
            .ThenBy(a => a.Account.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var account in ordered)
        {
            table.AddRow(
                Markup.Escape(account.Account.Name),
                account.Account.Platform.ToString(),
                account.Games.Count.ToString(CultureInfo.InvariantCulture));
        }

        console.Write(table);
    }
}
