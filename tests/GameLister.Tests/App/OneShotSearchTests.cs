using GameLister.App;
using GameLister.Core.Model;
using GameLister.Core.Storage;
using Spectre.Console.Testing;

namespace GameLister.Tests.App;

public class AppOptionsQueryTests
{
    [Fact]
    public void Parse_NoArgs_HasNoQuery()
        => Assert.False(AppOptions.Parse([]).IsOneShotSearch);

    [Fact]
    public void Parse_FlagsOnly_HasNoQuery()
        => Assert.False(AppOptions.Parse(["--verbose", "-d"]).IsOneShotSearch);

    [Fact]
    public void Parse_SingleWord_BecomesQuery()
        => Assert.Equal("elden", AppOptions.Parse(["elden"]).Query);

    [Fact]
    public void Parse_MultipleWords_JoinIntoOneQuery()
        => Assert.Equal("elden ring", AppOptions.Parse(["elden", "ring"]).Query);

    [Fact]
    public void Parse_QuotedPhrase_StaysIntact()
        => Assert.Equal("elden ring", AppOptions.Parse(["elden ring"]).Query);

    [Fact]
    public void Parse_QueryAlongsideFlags_KeepsBoth()
    {
        var options = AppOptions.Parse(["--verbose", "elden", "ring"]);

        Assert.True(options.Verbose);
        Assert.Equal("elden ring", options.Query);
    }
}

public sealed class OneShotSearchTests : IDisposable
{
    private readonly string _directory =
        Directory.CreateTempSubdirectory("gamelister-oneshot").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private LibrarySession NewSession() => new(
        new JsonLibraryStore(Path.Combine(_directory, "library.json")),
        new InMemorySecretStore());

    private LibrarySession SeededSession()
    {
        var session = NewSession();
        session.AddAccount(Platform.Steam, "76561190000000001", "main");
        session.ReplaceGames(Platform.Steam, "76561190000000001",
        [
            new Game("Elden Ring", "1245620"),
            new Game("Terraria", "105600"),
        ]);

        return session;
    }

    [Fact]
    public void Run_Match_PrintsResultAndReturnsZero()
    {
        var console = new TestConsole();
        console.Profile.Width = 200;

        var exitCode = OneShotSearch.Run(console, SeededSession(), "elden");

        Assert.Equal(0, exitCode);
        Assert.Contains("Elden Ring", console.Output, StringComparison.Ordinal);
        Assert.Contains("main", console.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void Run_NoMatch_ReturnsOne()
    {
        var console = new TestConsole();

        var exitCode = OneShotSearch.Run(console, SeededSession(), "zzzznothing");

        Assert.Equal(1, exitCode);
        Assert.Contains("No games matched", console.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void Run_EmptyLibrary_ExplainsAndReturnsOne()
    {
        var console = new TestConsole();

        var exitCode = OneShotSearch.Run(console, NewSession(), "elden");

        Assert.Equal(1, exitCode);
        Assert.Contains("library is empty", console.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void Run_Typo_StillFinds()
    {
        var console = new TestConsole();
        console.Profile.Width = 200;

        Assert.Equal(0, OneShotSearch.Run(console, SeededSession(), "teraria"));
        Assert.Contains("Terraria", console.Output, StringComparison.Ordinal);
    }
}
