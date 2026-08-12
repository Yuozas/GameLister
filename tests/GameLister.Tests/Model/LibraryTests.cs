using GameLister.Core.Model;

namespace GameLister.Tests.Model;

public class LibraryTests
{
    private static Account Steam(string id, string name) => new(Platform.Steam, id, name);

    [Fact]
    public void WithAccount_AddsAccount()
    {
        var library = new Library().WithAccount(Steam("76561190000000001", "main_account")).Value;
        Assert.Single(library.Accounts);
        Assert.Equal("main_account", library.Accounts[0].Account.Name);
        Assert.Empty(library.Accounts[0].Games);
    }

    [Fact]
    public void WithAccount_RejectsDuplicateIdentity()
    {
        var library = new Library().WithAccount(Steam("123", "a")).Value;
        var result = library.WithAccount(Steam("123", "different name"));
        Assert.False(result.IsSuccess);
        Assert.Contains("already exists", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void WithAccount_AllowsSameNameOnDifferentPlatforms()
    {
        // v2.1 keyed accounts by name alone and could not express this.
        var result = new Library()
            .WithAccount(new Account(Platform.Steam, "123", "yuozas")).Value
            .WithAccount(new Account(Platform.Epic, "abc", "yuozas"));

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Accounts.Count);
    }

    [Fact]
    public void WithGames_ReplacesGamesForThatAccount()
    {
        var library = new Library().WithAccount(Steam("123", "a")).Value
            .WithGames(Platform.Steam, "123", [new Game("Elden Ring", "1245620")]).Value;

        Assert.Single(library.Accounts[0].Games);
        Assert.Equal("Elden Ring", library.Accounts[0].Games[0].Name);
    }

    [Fact]
    public void WithGames_FailsForUnknownAccount()
    {
        var result = new Library().WithGames(Platform.Steam, "nope", [new Game("x")]);
        Assert.False(result.IsSuccess);
        Assert.Contains("no such account", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void WithoutAccount_RemovesAccount()
    {
        var library = new Library().WithAccount(Steam("123", "a")).Value
            .WithoutAccount(Platform.Steam, "123").Value;
        Assert.Empty(library.Accounts);
    }

    [Fact]
    public void Merge_IsIdempotent()
    {
        // Re-importing the same data must not duplicate anything.
        var source = new Library().WithAccount(Steam("123", "a")).Value
            .WithGames(Platform.Steam, "123", [new Game("Elden Ring")]).Value;

        var merged = source.Merge(source);

        Assert.Single(merged.Accounts);
        Assert.Single(merged.Accounts[0].Games);
    }

    [Fact]
    public void Merge_UnionsGamesForSameAccount()
    {
        var a = new Library().WithAccount(Steam("123", "a")).Value
            .WithGames(Platform.Steam, "123", [new Game("Elden Ring")]).Value;
        var b = new Library().WithAccount(Steam("123", "a")).Value
            .WithGames(Platform.Steam, "123", [new Game("VRChat")]).Value;

        var merged = a.Merge(b);

        Assert.Single(merged.Accounts);
        Assert.Equal(2, merged.Accounts[0].Games.Count);
    }
}
