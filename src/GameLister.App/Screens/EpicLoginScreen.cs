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
            "[green]3.[/] It shows a page of JSON. Select the whole line and paste it below - " +
            "the code is picked out for you.");
        console.WriteLine();
        console.MarkupLine(
            "[grey]Codes are single-use and expire within minutes, so paste it promptly.[/]");
        console.WriteLine();

        var epicSession = await PromptAndExchangeAsync(cancellationToken).ConfigureAwait(false);
        if (epicSession is null) return;

        Persist(epicSession);
    }

    /// <summary>
    /// Loops until a code is accepted or the user gives up, so a mistyped or expired code
    /// does not cost a walk back through the menu.
    /// </summary>
    private async Task<EpicSession?> PromptAndExchangeAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            var pasted = console.Prompt(
                new TextPrompt<string>("Paste here [grey](empty cancels)[/]:").AllowEmpty());

            if (string.IsNullOrWhiteSpace(pasted)) return null;

            var code = EpicAuthCode.Extract(pasted);

            if (!EpicAuthCode.LooksValid(code))
            {
                console.MarkupLine(
                    "[red]No authorization code found in that.[/] [grey]Expected a " +
                    "32-character code. Paste the whole JSON line, the redirect URL, or " +
                    "just the code itself.[/]");

                continue;
            }

            // Confirms extraction worked without echoing a credential.
            console.MarkupLine("[grey]Found a 32-character code. Exchanging...[/]");

            try
            {
                return await auth
                    .ExchangeAuthorizationCodeAsync(code!, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (EpicAuthException exception)
            {
                console.MarkupLine($"[red]{Markup.Escape(exception.Message)}[/]");
                console.WriteLine();

                if (!console.Confirm("Reload the redirect URL for a fresh code and try again?"))
                    return null;

                OpenBrowser(EpicAuthClient.RedirectUrl);
            }
        }
    }

    private void Persist(EpicSession epicSession)
    {
        secrets.Save(secrets.Load().WithEpic(epicSession.AccountId, epicSession.Tokens));

        var existing = session.Current.Find(Platform.Epic, epicSession.AccountId);
        if (existing is null)
        {
            var added = session.AddAccount(
                Platform.Epic, epicSession.AccountId, epicSession.DisplayName);

            if (!added.IsSuccess)
            {
                console.MarkupLine($"[red]{Markup.Escape(added.Error!)}[/]");
                return;
            }

            console.MarkupLine(
                $"[green]Signed in as '{Markup.Escape(epicSession.DisplayName)}'.[/] " +
                "[grey]Run Fetch to pull the library.[/]");
        }
        else
        {
            console.MarkupLine(
                $"[green]Re-authenticated '{Markup.Escape(epicSession.DisplayName)}'.[/]");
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
