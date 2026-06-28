using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Capabilities;
using CS2Observability.Core;
using GameModeManager.Shared;
using Microsoft.Extensions.Logging;

namespace CS2Observability.Integrations;

/// <summary>
/// Optional integration with <see href="https://github.com/nickj609/GameModeManager">GameModeManager</see>.
/// </summary>
public sealed class GameModeManagerBridge
{
    private static readonly PluginCapability<IGameModeApi> Capability = new("game_mode:api");

    private readonly PluginConfiguration _config;
    private readonly ILogger _logger;
    private IGameModeApi? _api;
    private bool _initialized;

    public GameModeManagerBridge(PluginConfiguration config, ILogger logger)
    {
        _config = config;
        _logger = logger;
    }

    public bool IsAvailable => _config.UseGameModeManager && _api is not null;

    public void Initialize()
    {
        if (_initialized || !_config.UseGameModeManager)
        {
            return;
        }

        _initialized = true;

        try
        {
            _api = Capability.Get();
            var currentMode = _api?.State.CurrentMode?.Name ?? "unknown";
            _logger.LogInformation("GameModeManager integration enabled (current mode: {Mode})", currentMode);
        }
        catch (Exception ex)
        {
            _api = null;
            _logger.LogDebug(ex, "GameModeManager not available; plugin gamemode detection disabled");
        }
    }

    public string? GetCurrentModeName()
    {
        if (!IsAvailable)
        {
            return null;
        }

        var name = _api!.State.CurrentMode?.Name;
        return string.IsNullOrWhiteSpace(name) ? null : name;
    }
}
