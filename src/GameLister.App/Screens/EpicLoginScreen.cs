using System.Diagnostics;
using GameLister.Core.Model;
using GameLister.Core.Secrets;
using GameLister.Sources.Epic;
using Spectre.Console;

namespace GameLister.App.Screens;

/// <summary>
/// The one-time interactive Epic login: open a browser, paste back a code.
/// </summary>
/// <remarks>
/// Epic has no API-key flow like Steam's, so this uses the launcher's own OAuth
/// endpoints. That is unofficial and unsupported, and the screen says so rather than
/// letting a future breakage look like a bug in this app.
/// </remarks>
public sealed class EpicLoginScreen(
    IAnsiConsole console,
    LibrarySession session,
    ISecretStore secrets,
    EpicAuthClient auth)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        console.WriteLine();
        console.MarkupLine(
            "[grey]Epic has no public API key like Steam. This signs in with the Epic[/] " +
            "[grey]launcher's own login, which is unofficial and can stop working when[/] " +
            "[grey]Epic changes it. Your login is stored encrypted on this machine only.[/]");
        console.WriteLine();

        if (!console.Confirm("Continue?")) return;

        OpenBrowser(EpicAuthClient.LoginUrl);

        console.WriteLine();
        console.MarkupLine("[green]1.[/] Sign in to Epic in the browser window.");
        console.MarkupLine("[green]2.[/] Then open this URL in the same browser:");
        console.WriteLine();
        console.MarkupLine($"   [blue underline]{EpicAuthClient.RedirectUrl}[/]");
        console.WriteLine();
        console.MarkupLine(
            "[green]3.[/] It shows a page of JSON. Copy the value of " +
            "[yellow]authorizationCode[/] and paste it below.");
        console.WriteLine();

        var code = console.Prompt(
            new TextPrompt<string>("Authorization code [grey](empty cancels)[/]:")
                .AllowEmpty()
                .Secret());

        if (string.IsNullOrWhiteSpace(code)) return;

        var session_ = await auth
            .ExchangeAuthorizationCodeAsync(code.Trim(), cancellationToken)
            .ConfigureAwait(false);

        secrets.Save(secrets.Load().WithEpic(session_.AccountId, session_.Tokens));

        var existing = session.Current.Find(Platform.Epic, session_.AccountId);
        if (existing is null)
        {
            var added = session.AddAccount(
                Platform.Epic, session_.AccountId, session_.DisplayName);

            if (!added.IsSuccess)
            {
                console.MarkupLine($"[red]{Markup.Escape(added.Error!)}[/]");
                return;
            }

            console.MarkupLine(
                $"[green]Signed in as '{Markup.Escape(session_.DisplayName)}'.[/] " +
                "[grey]Run Fetch to pull the library.[/]");
        }
        else
        {
            console.MarkupLine(
                $"[green]Re-authenticated '{Markup.Escape(session_.DisplayName)}'.[/]");
        }
    }

    private void OpenBrowser(string url)
    {
        try
        {
            using var process = Process.Start(
                new ProcessStartInfo(url) { UseShellExecute = true });

            console.MarkupLine("[grey]Opened your browser.[/]");
        }
        catch (Exception exception) when (
            exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // Never fatal — the user can always open it by hand.
            console.MarkupLine("[yellow]Could not open a browser. Open this yourself:[/]");
            console.MarkupLine($"   [blue underline]{url}[/]");
        }
    }
}
