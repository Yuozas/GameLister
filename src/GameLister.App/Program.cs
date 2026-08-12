using GameLister.App;
using GameLister.Core.Storage;
using Spectre.Console;

var options = AppOptions.Parse(args);

try
{
    var session = new LibrarySession(new JsonLibraryStore());

    AnsiConsole.Write(new FigletText("GameLister").Color(Color.SteelBlue));
    FirstRunImport.Offer(AnsiConsole.Console, session, AppPaths.BaseDirectory);

    await new AppShell(AnsiConsole.Console, session, options).RunAsync();

    return 0;
}
catch (Exception exception)
{
    // Startup failures only. Everything after the shell starts is handled inside it.
    AnsiConsole.MarkupLine($"[red]{Markup.Escape(exception.Message)}[/]");

    if (options.Verbose) AnsiConsole.WriteException(exception);

    return 1;
}
