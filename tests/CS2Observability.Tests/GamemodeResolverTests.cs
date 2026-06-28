using CS2Observability.Utils;
using Xunit;

namespace CS2Observability.Tests;

public class GamemodeResolverTests
{
    [Theory]
    [InlineData("Retakes", "retakes")]
    [InlineData("Practice Mode", "practice_mode")]
    [InlineData("  COMPETITIVE  ", "competitive")]
    public void NormalizeModeLabel_formats_labels(string input, string expected)
    {
        Assert.Equal(expected, GamemodeResolver.NormalizeModeLabel(input));
    }

    [Fact]
    public void ResolveDisplayGamemode_prefers_plugin_mode()
    {
        Assert.Equal("retakes", GamemodeResolver.ResolveDisplayGamemode("competitive", "retakes"));
    }

    [Fact]
    public void ResolveDisplayGamemode_falls_back_to_server_mode()
    {
        Assert.Equal("competitive", GamemodeResolver.ResolveDisplayGamemode("competitive", ""));
    }
}
