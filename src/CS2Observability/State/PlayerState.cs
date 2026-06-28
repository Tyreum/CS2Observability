using CS2Observability.Models;

namespace CS2Observability.State;

public sealed record PlayerState
{
    public ulong SteamId { get; init; }
    public string Name { get; init; } = string.Empty;
    public CsTeam Team { get; init; }
    public int Ping { get; init; }
    public int Score { get; init; }
    public DateTimeOffset ConnectedAt { get; init; }
    public double ConnectedSeconds { get; init; }
    public bool IsBot { get; init; }
}
