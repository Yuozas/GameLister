using GameLister.Core.Migration;
using GameLister.Core.Model;

namespace GameLister.Tests.Migration;

public sealed class LegacyImporterTests : IDisposable
{
    private readonly string _folder =
        Directory.CreateTempSubdirectory("gamelister-legacy").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private void PlaceFixture(string fixtureName, string targetName) =>
        File.Copy(Path.Combine("Fixtures", fixtureName), Path.Combine(_folder, targetName));

    [Fact]
    public void ImportFrom_EmptyFolder_Fails()
    {
        var result = LegacyImporter.ImportFrom(_folder, new Library());
        Assert.False(result.IsSuccess);
        Assert.Contains("no v2.1 data", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ImportFrom_SteamFile_CreatesSteamAccounts()
    {
        PlaceFixture("legacy-steam.json", "SteamGamesOwned.hahaha69joke");

        var outcome = LegacyImporter.ImportFrom(_folder, new Library()).Value;

        Assert.Equal(3, outcome.AccountsImported);
        Assert.Equal(4, outcome.GamesImported);
        Assert.All(outcome.Library.Accounts,
            a => Assert.Equal(Platform.Steam, a.Account.Platform));
    }

    [Fact]
    public void ImportFrom_PreservesSteamIds()
    {
        PlaceFixture("legacy-steam.json", "SteamGamesOwned.hahaha69joke");

        var outcome = LegacyImporter.ImportFrom(_folder, new Library()).Value;

        Assert.NotNull(outcome.Library.Find(Platform.Steam, "76561190000000001"));
    }

    [Fact]
    public void ImportFrom_ManualFile_CreatesManualAccountsKeyedByName()
    {
        PlaceFixture("legacy-manual.json", "GamesOwned.haha69joke");

        var outcome = LegacyImporter.ImportFrom(_folder, new Library()).Value;

        Assert.NotNull(outcome.Library.Find(Platform.Manual, "boxed copies"));
    }

    [Fact]
    public void ImportFrom_ApiKeyFile_ReturnsKey()
    {
        PlaceFixture("legacy-steam.json", "SteamGamesOwned.hahaha69joke");
        PlaceFixture("legacy-apikey.json", "apiKey.topSecret");

        var outcome = LegacyImporter.ImportFrom(_folder, new Library()).Value;

        Assert.Equal("FAKEAPIKEY0000000000000000000000", outcome.SteamApiKey);
    }

    [Fact]
    public void ImportFrom_RenamesSourceFilesToMigrated()
    {
        PlaceFixture("legacy-steam.json", "SteamGamesOwned.hahaha69joke");

        LegacyImporter.ImportFrom(_folder, new Library());

        Assert.False(File.Exists(Path.Combine(_folder, "SteamGamesOwned.hahaha69joke")));
        Assert.True(File.Exists(Path.Combine(_folder, "SteamGamesOwned.hahaha69joke.migrated")));
    }

    [Fact]
    public void ImportFrom_IsIdempotent()
    {
        PlaceFixture("legacy-steam.json", "SteamGamesOwned.hahaha69joke");
        var first = LegacyImporter.ImportFrom(_folder, new Library()).Value;

        // Simulate re-importing the same source folder.
        File.Move(
            Path.Combine(_folder, "SteamGamesOwned.hahaha69joke.migrated"),
            Path.Combine(_folder, "SteamGamesOwned.hahaha69joke"));

        var second = LegacyImporter.ImportFrom(_folder, first.Library).Value;

        Assert.Equal(3, second.Library.Accounts.Count);
        Assert.Equal(4, second.Library.Accounts.Sum(a => a.Games.Count));
    }

    [Fact]
    public void ImportFrom_CorruptFile_FailsWithoutRenaming()
    {
        var path = Path.Combine(_folder, "SteamGamesOwned.hahaha69joke");
        File.WriteAllText(path, "{ not json");

        var result = LegacyImporter.ImportFrom(_folder, new Library());

        Assert.False(result.IsSuccess);
        Assert.True(File.Exists(path));
    }
}
