using GameLister.Core.Model;

namespace GameLister.Tests.Model;

public class GameMergeTests
{
    [Fact]
    public void Merge_MigratedGameWithoutIdAndFetchedGameWithId_IsOneGame()
    {
        // The v2.1 import stores names only. A later Steam fetch supplies appids.
        // Keying on "PlatformId ?? name" put these in two different key spaces, so the
        // first fetch duplicated every migrated game.
        var existing = new[] { new Game("Terraria") };
        var incoming = new[] { new Game("Terraria", "105600") };

        var merged = GameMerge.Merge(existing, incoming);

        Assert.Single(merged);
    }

    [Fact]
    public void Merge_PrefersTheVersionCarryingAPlatformId()
    {
        var merged = GameMerge.Merge(
            [new Game("Terraria")],
            [new Game("Terraria", "105600")]);

        Assert.Equal("105600", merged[0].PlatformId);
    }

    [Fact]
    public void Merge_MatchesOnNameCaseAndPunctuationInsensitively()
    {
        var merged = GameMerge.Merge(
            [new Game("ELDEN RING")],
            [new Game("Elden Ring", "1245620")]);

        Assert.Single(merged);
    }

    [Fact]
    public void Merge_SamePlatformIdDifferentName_IsOneGame()
    {
        // Publishers rename games; the appid is the stable identity.
        var merged = GameMerge.Merge(
            [new Game("Old Name", "105600")],
            [new Game("New Name", "105600")]);

        Assert.Single(merged);
        Assert.Equal("New Name", merged[0].Name);
    }

    [Fact]
    public void Merge_KeepsGamesThatOnlyExistLocally()
    {
        var merged = GameMerge.Merge(
            [new Game("Boxed Copy")],
            [new Game("Terraria", "105600")]);

        Assert.Equal(2, merged.Count);
    }

    [Fact]
    public void Merge_DeduplicatesAlreadyDuplicatedExistingGames()
    {
        // Libraries written before this fix already contain duplicates; merging must
        // collapse them rather than preserve the damage forever.
        var existing = new[] { new Game("Terraria"), new Game("Terraria", "105600") };

        var merged = GameMerge.Merge(existing, []);

        Assert.Single(merged);
    }

    [Fact]
    public void Merge_FillsInPlaytimeTheStoredCopyLacks()
    {
        var merged = GameMerge.Merge(
            [new Game("Terraria")],
            [new Game("Terraria", "105600", 500)]);

        Assert.Single(merged);
        Assert.Equal(500, merged[0].PlaytimeMinutes);
    }

    [Fact]
    public void Merge_NeverOverwritesKnownPlaytimeWithNull()
    {
        // A manually re-added game must not erase playtime the platform already reported.
        var merged = GameMerge.Merge(
            [new Game("Terraria", "105600", 500)],
            [new Game("Terraria")]);

        Assert.Single(merged);
        Assert.Equal(500, merged[0].PlaytimeMinutes);
    }

    [Fact]
    public void Merge_IsIdempotent()
    {
        var incoming = new[] { new Game("Terraria", "105600") };

        var once = GameMerge.Merge([], incoming);
        var twice = GameMerge.Merge(once, incoming);

        Assert.Single(twice);
    }

    [Fact]
    public void Merge_PreservesOrderOfIncomingThenLocalOnly()
    {
        var merged = GameMerge.Merge(
            [new Game("Local Only")],
            [new Game("Terraria", "105600")]);

        Assert.Equal("Terraria", merged[0].Name);
        Assert.Equal("Local Only", merged[1].Name);
    }
}
