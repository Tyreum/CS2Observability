namespace CS2Observability.State;

public sealed class StateManager
{
    private readonly object _lock = new();
    private ServerState _server = new() { Online = false };
    private MatchState _match = new();
    private readonly Dictionary<ulong, PlayerState> _players = new();

    public void SetOnline(bool online)
    {
        lock (_lock)
        {
            _server = _server with { Online = online };
        }
    }

    public void UpdateServer(Action<ServerState> mutate)
    {
        lock (_lock)
        {
            var current = _server;
            mutate(current);
        }
    }

    public void SetServer(ServerState server)
    {
        lock (_lock)
        {
            _server = server;
        }
    }

    public void SetMatch(MatchState match)
    {
        lock (_lock)
        {
            _match = match;
        }
    }

    public void UpsertPlayer(PlayerState player)
    {
        lock (_lock)
        {
            _players[player.SteamId] = player;
        }
    }

    public void RemovePlayer(ulong steamId)
    {
        lock (_lock)
        {
            _players.Remove(steamId);
        }
    }

    public void ReplacePlayers(IEnumerable<PlayerState> players)
    {
        lock (_lock)
        {
            var now = DateTimeOffset.UtcNow;
            var merged = new Dictionary<ulong, PlayerState>();

            foreach (var player in players)
            {
                if (_players.TryGetValue(player.SteamId, out var existing))
                {
                    merged[player.SteamId] = player with
                    {
                        ConnectedAt = existing.ConnectedAt,
                        ConnectedSeconds = (now - existing.ConnectedAt).TotalSeconds
                    };
                }
                else
                {
                    merged[player.SteamId] = player with
                    {
                        ConnectedAt = now,
                        ConnectedSeconds = 0
                    };
                }
            }

            _players.Clear();
            foreach (var (steamId, player) in merged)
            {
                _players[steamId] = player;
            }
        }
    }

    public ObservabilitySnapshot GetSnapshot()
    {
        lock (_lock)
        {
            return new ObservabilitySnapshot(
                _server,
                _players.Values.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList(),
                _match,
                DateTimeOffset.UtcNow);
        }
    }
}
