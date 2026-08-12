using GameLister.App;
using GameLister.Core.Model;
using GameLister.Core.Storage;

namespace GameLister.Tests.App;

public sealed class LibrarySessionTests : IDisposable
{
    private readonly string _directory =
        Directory.CreateTempSubdirectory("gamelister-session").FullName;

    private string LibraryPath => Path.Combine(_directory, "library.json");

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private LibrarySession NewSession() => new(new JsonLibraryStore(LibraryPath));

    [Fact]
    public void AddManualAccount_PersistsImmediately()
    {
        var session = NewSession();
        Assert.True(session.AddManualAccount("boxed copies").IsSuccess);

        // A brand new session reading the same file must see it.
        Assert.NotNull(NewSession().Current.Find(Platform.Manual, "boxed copies"));
    }

    [Fact]
    public void AddManualAccount_RejectsDuplicate()
    {
        var session = NewSession();
        session.AddManualAccount("dupe");

        var result = session.AddManualAccount("dupe");

        Assert.False(result.IsSuccess);
        Assert.Contains("already exists", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void AddManualAccount_RejectsBlankName()
        => Assert.False(NewSession().AddManualAccount("   ").IsSuccess);

    [Fact]
    public void RemoveAccount_PersistsImmediately()
    {
        var session = NewSession();
        session.AddManualAccount("gone");

        Assert.True(session.RemoveAccount(Platform.Manual, "gone").IsSuccess);
        Assert.Empty(NewSession().Current.Accounts);
    }

    [Fact]
    public void RemoveAccount_UnknownAccountFails()
        => Assert.False(NewSession().RemoveAccount(Platform.Steam, "nope").IsSuccess);

    [Fact]
    public void ReplaceGames_PersistsImmediately()
    {
        var session = NewSession();
        session.AddManualAccount("shelf");

        var result = session.ReplaceGames(
            Platform.Manual, "shelf", [new Game("Heroes of Might and Magic III")]);

        Assert.True(result.IsSuccess);
        Assert.Single(NewSession().Current.Find(Platform.Manual, "shelf")!.Games);
    }

    [Fact]
    public void TotalGames_CountsAcrossAccounts()
    {
        var session = NewSession();
        session.AddManualAccount("a");
        session.AddManualAccount("b");
        session.ReplaceGames(Platform.Manual, "a", [new Game("One"), new Game("Two")]);
        session.ReplaceGames(Platform.Manual, "b", [new Game("Three")]);

        Assert.Equal(3, session.TotalGames);
    }

    [Fact]
    public void Search_UsesCurrentLibrary()
    {
        var session = NewSession();
        session.AddManualAccount("a");
        session.ReplaceGames(Platform.Manual, "a", [new Game("Elden Ring")]);

        var hits = session.Search("elden", 20);

        Assert.Single(hits);
        Assert.Equal("Elden Ring", hits[0].Game.Name);
    }

    [Fact]
    public void ImportFrom_MissingFolder_Fails()
        => Assert.False(NewSession().ImportFrom(Path.Combine(_directory, "nope")).IsSuccess);
}
