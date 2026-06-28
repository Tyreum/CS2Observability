using System.Text.Json;
using CS2Observability.Core;
using CS2Observability.Models;

namespace CS2Observability.Logging;

public sealed class EventLogger
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly PluginConfiguration _config;

    public EventLogger(PluginConfiguration config)
    {
        _config = config;
    }

    public void Log(ObservabilityEvent observabilityEvent)
    {
        if (!_config.StructuredLoggingEnabled)
        {
            return;
        }

        var payload = new Dictionary<string, object>
        {
            ["source"] = "CS2Observability",
            ["level"] = "info",
            ["event"] = observabilityEvent.Event,
            ["ts"] = observabilityEvent.Timestamp.UtcDateTime.ToString("o")
        };

        foreach (var (key, value) in observabilityEvent.Properties)
        {
            payload[key] = value;
        }

        var json = JsonSerializer.Serialize(payload, JsonOptions);
        Console.WriteLine(json);
    }
}
