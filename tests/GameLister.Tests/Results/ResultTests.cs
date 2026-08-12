using GameLister.Core.Results;

namespace GameLister.Tests.Results;

public class ResultTests
{
    [Fact]
    public void Success_HasNoError()
    {
        var result = Result.Success();
        Assert.True(result.IsSuccess);
        Assert.Null(result.Error);
    }

    [Fact]
    public void Failure_CarriesError()
    {
        var result = Result.Failure("no such account");
        Assert.False(result.IsSuccess);
        Assert.Equal("no such account", result.Error);
    }

    [Fact]
    public void Failure_RejectsEmptyError()
    {
        // An empty error string is exactly the v2.1 bug: indistinguishable from success.
        Assert.Throws<ArgumentException>(() => Result.Failure(""));
    }

    [Fact]
    public void GenericSuccess_ExposesValue()
    {
        var result = Result<int>.Success(42);
        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Value);
    }

    [Fact]
    public void GenericFailure_ThrowsOnValueAccess()
    {
        var result = Result<int>.Failure("nope");
        Assert.False(result.IsSuccess);
        Assert.Throws<InvalidOperationException>(() => _ = result.Value);
    }
}
