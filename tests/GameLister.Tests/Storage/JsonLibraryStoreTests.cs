using GameLister.Core.Model;
using GameLister.Core.Storage;

namespace GameLister.Tests.Storage;

public sealed class JsonLibraryStoreTests : IDisposable
{
    private readonly string _directory =
        Directory.CreateTempSubdirectory("gamelister-tests").FullName;

    private string LibraryPath => Path.Combine(_directory, "library.json");

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private static Library SampleLibrary(string gameName) =>
        new Library()
            .WithAccount(new Account(Platform.Steam, "76561190000000001", "main_account")).Value
            .WithGames(Platform.Steam, "76561190000000001", [new Game(gameName, "1245620")]).Value;

    [Fact]
    public void Load_MissingFile_ReturnsEmptyLibrary()
    {
        var store = new JsonLibraryStore(LibraryPath);
        var library = store.Load();
        Assert.Empty(library.Accounts);
        Assert.Equal(Library.CurrentSchemaVersion, library.SchemaVersion);
    }

    [Fact]
    public void SaveThenLoad_RoundTrips()
    {
        var store = new JsonLibraryStore(LibraryPath);
        store.Save(SampleLibrary("Elden Ring"));

        var loaded = store.Load();

        Assert.Single(loaded.Accounts);
        Assert.Equal("main_account", loaded.Accounts[0].Account.Name);
        Assert.Equal(Platform.Steam, loaded.Accounts[0].Account.Platform);
        Assert.Equal("Elden Ring", loaded.Accounts[0].Games[0].Name);
        Assert.Equal("1245620", loaded.Accounts[0].Games[0].PlatformId);
    }

    [Fact]
    public void Save_LeavesNoTempFileBehind()
    {
        var store = new JsonLibraryStore(LibraryPath);
        store.Save(SampleLibrary("Elden Ring"));
        Assert.Empty(Directory.GetFiles(_directory, "*.tmp"));
    }

    [Fact]
    public void Save_FailingMidWrite_LeavesPreviousLibraryIntact()
    {
        var store = new JsonLibraryStore(LibraryPath);
        store.Save(SampleLibrary("Elden Ring"));

        // A game list that throws while being enumerated forces a mid-write failure.
        var poisoned = new Library
        {
            Accounts =
            [
                new AccountLibrary(new Account(Platform.Steam, "1", "x"), new PoisonGameList()),
            ],
        };

        Assert.ThrowsAny<Exception>(() => store.Save(poisoned));

        // The original file must be untouched. v2.1 used File.Create, which truncated
        // the destination before serializing, so this scenario destroyed the library.
        var reloaded = store.Load();
        Assert.Single(reloaded.Accounts);
        Assert.Equal("Elden Ring", reloaded.Accounts[0].Games[0].Name);
        Assert.Empty(Directory.GetFiles(_directory, "*.tmp"));
    }

    [Fact]
    public void Load_CorruptFile_ThrowsTypedException()
    {
        File.WriteAllText(LibraryPath, "{ this is not json");
        var store = new JsonLibraryStore(LibraryPath);

        var exception = Assert.Throws<LibraryStorageException>(store.Load);
        Assert.Contains(LibraryPath, exception.Message, StringComparison.Ordinal);
    }

    private sealed class PoisonGameList : IReadOnlyList<Game>
    {
        public Game this[int index] => throw new InvalidOperationException("poison");

        public int Count => 1;

        public IEnumerator<Game> GetEnumerator() => throw new InvalidOperationException("poison");

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
            => GetEnumerator();
    }
}
