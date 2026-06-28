using System.Text.Json;
using System.Text.Json.Serialization;
using CS2Observability.Models;

namespace CS2Observability.Core;

public sealed class PluginConfiguration
{
    public int HttpPort { get; set; } = PluginConstants.DefaultHttpPort;

    public string HttpBindAddress { get; set; } = "*";

    public bool MetricsEnabled { get; set; } = true;

    public bool StructuredLoggingEnabled { get; set; } = true;

    /// <summary>Read active mode from GameModeManager when installed (cs2-modded-server, etc.).</summary>
    public bool UseGameModeManager { get; set; } = true;

    public int RefreshIntervalSeconds { get; set; } = PluginConstants.DefaultRefreshIntervalSeconds;

    public int MaxEventHistory { get; set; } = PluginConstants.DefaultMaxEventHistory;

    public void Validate()
    {
        if (HttpPort is < 1 or > 65535)
        {
            throw new InvalidOperationException($"HttpPort must be between 1 and 65535. Got: {HttpPort}");
        }

        if (RefreshIntervalSeconds < 1)
        {
            throw new InvalidOperationException($"RefreshIntervalSeconds must be at least 1. Got: {RefreshIntervalSeconds}");
        }

        if (MaxEventHistory < 10)
        {
            throw new InvalidOperationException($"MaxEventHistory must be at least 10. Got: {MaxEventHistory}");
        }

        if (string.IsNullOrWhiteSpace(HttpBindAddress))
        {
            throw new InvalidOperationException("HttpBindAddress cannot be empty.");
        }
    }
}

public static class ConfigurationLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static PluginConfiguration Load(string moduleDirectory)
    {
        var configPath = Path.Combine(moduleDirectory, PluginConstants.ConfigFileName);
        var config = new PluginConfiguration();

        if (File.Exists(configPath))
        {
            var json = File.ReadAllText(configPath);
            var loaded = JsonSerializer.Deserialize<PluginConfiguration>(json, JsonOptions);
            if (loaded is not null)
            {
                config = loaded;
            }
        }

        config.Validate();
        return config;
    }
}
