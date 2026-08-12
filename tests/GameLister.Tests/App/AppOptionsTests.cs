using GameLister.App;

namespace GameLister.Tests.App;

public class AppOptionsTests
{
    [Fact]
    public void Parse_NoArgs_VerboseOff()
        => Assert.False(AppOptions.Parse([]).Verbose);

    [Fact]
    public void Parse_VerboseFlag_VerboseOn()
        => Assert.True(AppOptions.Parse(["--verbose"]).Verbose);

    [Fact]
    public void Parse_ShortVerboseFlag_VerboseOn()
        => Assert.True(AppOptions.Parse(["-v"]).Verbose);

    [Fact]
    public void Parse_IsCaseInsensitive()
        => Assert.True(AppOptions.Parse(["--VERBOSE"]).Verbose);

    [Fact]
    public void Parse_UnknownArgs_AreIgnored()
        => Assert.False(AppOptions.Parse(["--wat", "nonsense"]).Verbose);
}
