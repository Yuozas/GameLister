using GameLister.App;
using GameLister.Core.Secrets;
using GameLister.Core.Sources;
using GameLister.Core.Storage;
using GameLister.Sources.Steam;
using Spectre.Console;

var options = AppOptions.Parse(args);

try
{
    var secrets = new DpapiSecretStore();
    var session = new LibrarySession(new JsonLibraryStore(), secrets);

    // One client for the whole process, not one per request as v2.1 did.
    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };

    IReadOnlyList<IGameSource> BuildSources()
    {
        var key = secrets.Load().SteamApiKey;
        return string.IsNullOrWhiteSpace(key)
            ? []
            : new IGameSource[] { new SteamGameSource(http, key) };
    }

    AnsiConsole.Write(new FigletText("GameLister").Color(Color.SteelBlue));
    FirstRunImport.Offer(AnsiConsole.Console, session, AppPaths.BaseDirectory);

    await new AppShell(AnsiConsole.Console, session, secrets, BuildSources, options).RunAsync();

    return 0;
}
catch (Exception exception)
{
    // Startup failures only. Everything after the shell starts is handled inside it.
    AnsiConsole.MarkupLine($"[red]{Markup.Escape(exception.Message)}[/]");

    if (options.Verbose) AnsiConsole.WriteException(exception);

    return 1;
}
