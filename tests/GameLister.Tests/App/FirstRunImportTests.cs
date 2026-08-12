using GameLister.App;
using GameLister.Core.Model;
using GameLister.Core.Storage;
using Spectre.Console.Testing;

namespace GameLister.Tests.App;

public sealed class FirstRunImportTests : IDisposable
{
    private readonly string _directory =
        Directory.CreateTempSubdirectory("gamelister-firstrun").FullName;

    private readonly InMemorySecretStore _secrets = new();

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private LibrarySession NewSession() =>
        new(new JsonLibraryStore(Path.Combine(_directory, "library.json")), _secrets);

    private static TestConsole NewConsole()
    {
        var console = new TestConsole();
        console.Profile.Capabilities.Interactive = true;
        return console;
    }

    private void PlaceLegacySteamFile() => File.Copy(
        Path.Combine("Fixtures", "legacy-steam.json"),
        Path.Combine(_directory, "SteamGamesOwned.hahaha69joke"));

    [Fact]
    public void LegacyDataExistsIn_EmptyFolder_IsFalse()
        => Assert.False(FirstRunImport.LegacyDataExistsIn(_directory));

    [Fact]
    public void LegacyDataExistsIn_WithSteamFile_IsTrue()
    {
        PlaceLegacySteamFile();
        Assert.True(FirstRunImport.LegacyDataExistsIn(_directory));
    }

    [Fact]
    public void Offer_NoLegacyData_DoesNothing()
    {
        var console = NewConsole();

        Assert.False(FirstRunImport.Offer(console, NewSession(), _directory));
        Assert.Empty(console.Output);
    }

    [Fact]
    public void Offer_AcceptedImport_LoadsLibrary()
    {
        PlaceLegacySteamFile();

        var console = NewConsole();
        console.Input.PushTextWithEnter("y");

        var session = NewSession();

        Assert.True(FirstRunImport.Offer(console, session, _directory));
        Assert.Equal(3, session.Current.Accounts.Count);
        Assert.Equal(4, session.TotalGames);
    }

    [Fact]
    public void Offer_Declined_LeavesLibraryEmptyAndFilesUntouched()
    {
        PlaceLegacySteamFile();

        var console = NewConsole();
        console.Input.PushTextWithEnter("n");

        var session = NewSession();

        Assert.False(FirstRunImport.Offer(console, session, _directory));
        Assert.Empty(session.Current.Accounts);

        // Declining must not rename the user's only copy.
        Assert.True(File.Exists(Path.Combine(_directory, "SteamGamesOwned.hahaha69joke")));
    }

    [Fact]
    public void Offer_LibraryAlreadyPopulated_DoesNothing()
    {
        PlaceLegacySteamFile();

        var session = NewSession();
        session.AddManualAccount("existing");
        session.ReplaceGames(Platform.Manual, "existing", [new Game("Something")]);

        var console = NewConsole();

        Assert.False(FirstRunImport.Offer(console, session, _directory));
        Assert.Empty(console.Output);
    }
}

