namespace CS2Observability.State;

public sealed record ServerState
{
    public bool Online { get; init; }
    public string Hostname { get; init; } = string.Empty;
    public string Map { get; init; } = string.Empty;

    /// <summary>Vanilla CS2 mode from game_type / game_mode (e.g. competitive, casual).</summary>
    public string ServerMode { get; init; } = "unknown";

    /// <summary>Plugin-managed mode from GameModeManager (e.g. retakes, surf). Empty when unavailable.</summary>
    public string PluginGamemode { get; init; } = string.Empty;

    /// <summary>Primary display mode: <see cref="PluginGamemode"/> when set, else <see cref="ServerMode"/>.</summary>
    public string Gamemode => string.IsNullOrWhiteSpace(PluginGamemode) ? ServerMode : PluginGamemode;

    public int MaxPlayers { get; init; }
    public int PlayerCount { get; init; }
    public int BotCount { get; init; }
    public double UptimeSeconds { get; init; }
    public int Tickrate { get; init; }
}
