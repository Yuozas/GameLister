using GameLister.Core.Model;
using GameLister.Core.Sources;

namespace GameLister.Tests.Sources;

public class GameFetchResultTests
{
    [Fact]
    public void Ok_HasNoWarning()
    {
        var result = GameFetchResult.Ok([new Game("Elden Ring")]);
        Assert.Single(result.Games);
        Assert.Null(result.Warning);
    }

    [Fact]
    public void WithWarning_CarriesWarning()
    {
        var result = GameFetchResult.WithWarning([], "profile is private");
        Assert.Empty(result.Games);
        Assert.Equal("profile is private", result.Warning);
    }

    [Fact]
    public void WithWarning_RejectsEmptyWarning()
        => Assert.Throws<ArgumentException>(() => GameFetchResult.WithWarning([], " "));
}
