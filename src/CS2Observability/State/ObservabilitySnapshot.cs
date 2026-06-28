namespace CS2Observability.State;

public sealed record ObservabilitySnapshot(
    ServerState Server,
    IReadOnlyList<PlayerState> Players,
    MatchState Match,
    DateTimeOffset CapturedAt);
