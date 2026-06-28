using CS2Observability.Core;
using Xunit;

namespace CS2Observability.Tests;

public class ConfigurationTests
{
    [Fact]
    public void Validate_rejects_invalid_port()
    {
        var config = new PluginConfiguration { HttpPort = 0 };
        Assert.Throws<InvalidOperationException>(() => config.Validate());
    }

    [Fact]
    public void Validate_rejects_refresh_interval_below_one()
    {
        var config = new PluginConfiguration { RefreshIntervalSeconds = 0 };
        Assert.Throws<InvalidOperationException>(() => config.Validate());
    }

    [Fact]
    public void Validate_accepts_defaults()
    {
        var config = new PluginConfiguration();
        config.Validate();
    }
}
