namespace CS2Observability.Models;

public static class ObservabilityEventTypes
{
    public const string PlayerJoin = "player_join";
    public const string PlayerDisconnect = "player_disconnect";
    public const string PlayerTeamChange = "player_team_change";
    public const string MapChange = "map_change";
    public const string GamemodeChange = "gamemode_change";
    public const string RoundStart = "round_start";
    public const string RoundEnd = "round_end";
    public const string BombPlanted = "bomb_planted";
    public const string BombDefused = "bomb_defused";
    public const string BombExploded = "bomb_exploded";
}

public sealed record ObservabilityEvent
{
    public required string Event { get; init; }
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
    public Dictionary<string, string> Properties { get; init; } = new();
}
