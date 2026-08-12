using GameLister.App;
using GameLister.App.Screens;
using GameLister.Core.Secrets;
using GameLister.Core.Sources;
using GameLister.Core.Storage;
using GameLister.Sources.Epic;
using GameLister.Sources.Steam;
using Spectre.Console;

var options = AppOptions.Parse(args);

try
{
    var secrets = new DpapiSecretStore();
    var session = new LibrarySession(new JsonLibraryStore(), secrets);

    // One client for the whole process, not one per request as v2.1 did.
    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };

    var epicAuth = new EpicAuthClient(http);
    var epicLibrary = new EpicLibraryClient(http);

    // Re-evaluated per fetch, so saving a key or signing in takes effect without a restart.
    IReadOnlyList<IGameSource> BuildSources()
    {
        var current = secrets.Load();
        var sources = new List<IGameSource>();

        if (!string.IsNullOrWhiteSpace(current.SteamApiKey))
            sources.Add(new SteamGameSource(http, current.SteamApiKey));

        if (current.HasAnyEpicAccount)
            sources.Add(new EpicGameSource(epicAuth, epicLibrary, secrets));

        return sources;
    }

    AnsiConsole.Write(new FigletText("GameLister").Color(Color.SteelBlue));
    FirstRunImport.Offer(AnsiConsole.Console, session, AppPaths.BaseDirectory);

    await new AppShell(
        AnsiConsole.Console,
        session,
        secrets,
        BuildSources,
        () => new EpicLoginScreen(AnsiConsole.Console, session, secrets, epicAuth),
        options).RunAsync();

    return 0;
}
catch (Exception exception)
{
    // Startup failures only. Everything after the shell starts is handled inside it.
    AnsiConsole.MarkupLine($"[red]{Markup.Escape(exception.Message)}[/]");

    if (options.Verbose) AnsiConsole.WriteException(exception);

    return 1;
}
