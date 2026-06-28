using CounterStrikeSharp.API.Modules.Cvars;
using CS2Observability.Integrations;

namespace CS2Observability.Utils;

public static class GamemodeResolver
{
    public static string ResolveServerMode()
    {
        var gameType = ConVar.Find("game_type")?.GetPrimitiveValue<int>() ?? -1;
        var gameMode = ConVar.Find("game_mode")?.GetPrimitiveValue<int>() ?? -1;

        return (gameType, gameMode) switch
        {
            (0, 0) => "casual",
            (0, 1) => "competitive",
            (0, 2) => "wingman",
            (1, 0) => "arms_race",
            (1, 1) => "demolition",
            (1, 2) => "deathmatch",
            _ => $"type{gameType}_mode{gameMode}"
        };
    }

    public static string ResolvePluginGamemode(GameModeManagerBridge? bridge)
    {
        if (bridge is null || !bridge.IsAvailable)
        {
            return string.Empty;
        }

        var name = bridge.GetCurrentModeName();
        return string.IsNullOrWhiteSpace(name) ? string.Empty : NormalizeModeLabel(name);
    }

  /// <summary>Primary display label: plugin mode when set, otherwise vanilla server mode.</summary>
    public static string ResolveDisplayGamemode(string serverMode, string pluginGamemode)
    {
        return string.IsNullOrWhiteSpace(pluginGamemode) ? serverMode : pluginGamemode;
    }

    public static string NormalizeModeLabel(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return value.Trim().ToLowerInvariant().Replace(' ', '_');
    }
}
