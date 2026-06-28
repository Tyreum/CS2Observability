using CS2Observability.Models;

namespace CS2Observability.State;

public sealed record MatchState
{
    public int Round { get; init; }
    public int ScoreCt { get; init; }
    public int ScoreT { get; init; }
    public MatchPhase Phase { get; init; } = MatchPhase.Unknown;
    public bool BombPlanted { get; init; }
}
