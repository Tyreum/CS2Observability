using CS2Observability.Models;
using CS2Observability.State;
using PromMetrics = global::Prometheus.Metrics;
using Prometheus;

namespace CS2Observability.Metrics;

public sealed class MetricRegistry
{
    private static readonly Gauge ServerUp = PromMetrics.CreateGauge(
        "cs2_server_up",
        "1 if the CS2 server plugin is loaded and online.");

    private static readonly Gauge ServerUptimeSeconds = PromMetrics.CreateGauge(
        "cs2_server_uptime_seconds",
        "Server uptime in seconds.");

    private static readonly Gauge MapInfo = PromMetrics.CreateGauge(
        "cs2_map_info",
        "Current map (value 1 for active map label).",
        new GaugeConfiguration { LabelNames = ["map"] });

    private static readonly Gauge GamemodeInfo = PromMetrics.CreateGauge(
        "cs2_gamemode_info",
        "Active plugin/custom gamemode when set, otherwise vanilla server mode.",
        new GaugeConfiguration { LabelNames = ["mode"] });

    private static readonly Gauge ServerModeInfo = PromMetrics.CreateGauge(
        "cs2_server_mode_info",
        "Vanilla CS2 server mode from game_type/game_mode (e.g. competitive, casual).",
        new GaugeConfiguration { LabelNames = ["mode"] });

    private static readonly Gauge PluginGamemodeInfo = PromMetrics.CreateGauge(
        "cs2_plugin_gamemode_info",
        "Plugin-managed gamemode from GameModeManager (e.g. retakes).",
        new GaugeConfiguration { LabelNames = ["mode"] });

    private static readonly Gauge Tickrate = PromMetrics.CreateGauge(
        "cs2_tickrate",
        "Server tickrate.");

    private static readonly Gauge MaxPlayers = PromMetrics.CreateGauge(
        "cs2_max_players",
        "Maximum player slots.");

    private static readonly Gauge Players = PromMetrics.CreateGauge(
        "cs2_players",
        "Connected human players (excluding spectators and bots).");

    private static readonly Gauge PlayersCt = PromMetrics.CreateGauge(
        "cs2_players_ct",
        "Connected Counter-Terrorist players.");

    private static readonly Gauge PlayersT = PromMetrics.CreateGauge(
        "cs2_players_t",
        "Connected Terrorist players.");

    private static readonly Gauge Bots = PromMetrics.CreateGauge(
        "cs2_bots",
        "Connected bot count.");

    private static readonly Gauge PlayerPing = PromMetrics.CreateGauge(
        "cs2_player_ping",
        "Per-player ping in milliseconds.",
        new GaugeConfiguration { LabelNames = ["player", "steamid"] });

    private static readonly Gauge PlayerScore = PromMetrics.CreateGauge(
        "cs2_player_score",
        "Per-player score.",
        new GaugeConfiguration { LabelNames = ["player", "steamid"] });

    private static readonly Gauge PlayerConnectedSeconds = PromMetrics.CreateGauge(
        "cs2_player_connected_seconds",
        "Seconds since the player connected.",
        new GaugeConfiguration { LabelNames = ["player", "steamid"] });

    private static readonly Gauge Round = PromMetrics.CreateGauge(
        "cs2_round",
        "Current round number.");

    private static readonly Gauge ScoreCt = PromMetrics.CreateGauge(
        "cs2_score_ct",
        "Counter-Terrorist round wins.");

    private static readonly Gauge ScoreT = PromMetrics.CreateGauge(
        "cs2_score_t",
        "Terrorist round wins.");

    private static readonly Gauge BombPlanted = PromMetrics.CreateGauge(
        "cs2_bomb_planted",
        "1 if the bomb is currently planted.");

    private static readonly Gauge PhaseInfo = PromMetrics.CreateGauge(
        "cs2_phase_info",
        "Current match phase (value 1 for active phase label).",
        new GaugeConfiguration { LabelNames = ["phase"] });

    private static readonly Counter PlayerJoinsTotal = PromMetrics.CreateCounter(
        "cs2_player_joins_total",
        "Total player connections since plugin load.");

    private static readonly Counter PlayerDisconnectsTotal = PromMetrics.CreateCounter(
        "cs2_player_disconnects_total",
        "Total player disconnections since plugin load.");

    private static readonly Counter MapChangesTotal = PromMetrics.CreateCounter(
        "cs2_map_changes_total",
        "Total map changes since plugin load.",
        new CounterConfiguration { LabelNames = ["map"] });

    private static readonly Counter PluginGamemodeChangesTotal = PromMetrics.CreateCounter(
        "cs2_plugin_gamemode_changes_total",
        "Total plugin gamemode changes since plugin load.",
        new CounterConfiguration { LabelNames = ["mode"] });

    private readonly object _syncLock = new();
    private string? _activeMap;
    private string? _activeGamemode;
    private string? _activeServerMode;
    private string? _activePluginGamemode;
    private string? _activePhase;
    private readonly HashSet<(string Player, string SteamId)> _activePlayerLabels = new();

    public void SetServerOnline(bool online)
    {
        ServerUp.Set(online ? 1 : 0);
    }

    public void RecordEvent(ObservabilityEvent observabilityEvent)
    {
        switch (observabilityEvent.Event)
        {
            case ObservabilityEventTypes.PlayerJoin:
                PlayerJoinsTotal.Inc();
                break;
            case ObservabilityEventTypes.PlayerDisconnect:
                PlayerDisconnectsTotal.Inc();
                break;
            case ObservabilityEventTypes.MapChange:
                if (observabilityEvent.Properties.TryGetValue("map", out var map))
                {
                    MapChangesTotal.WithLabels(map).Inc();
                }
                break;
            case ObservabilityEventTypes.GamemodeChange:
                if (observabilityEvent.Properties.TryGetValue("pluginGamemode", out var mode)
                    && !string.IsNullOrWhiteSpace(mode))
                {
                    PluginGamemodeChangesTotal.WithLabels(mode).Inc();
                }
                break;
        }
    }

    public void SyncFromSnapshot(ObservabilitySnapshot snapshot)
    {
        lock (_syncLock)
        {
            var server = snapshot.Server;
            var match = snapshot.Match;

            ServerUp.Set(server.Online ? 1 : 0);
            ServerUptimeSeconds.Set(server.UptimeSeconds);
            Tickrate.Set(server.Tickrate);
            MaxPlayers.Set(server.MaxPlayers);
            Players.Set(server.PlayerCount);
            Bots.Set(server.BotCount);

            var playersCt = snapshot.Players.Count(p => p.Team == CsTeam.CounterTerrorist && !p.IsBot);
            var playersT = snapshot.Players.Count(p => p.Team == CsTeam.Terrorist && !p.IsBot);
            PlayersCt.Set(playersCt);
            PlayersT.Set(playersT);

            SyncInfoLabel(MapInfo, ref _activeMap, NormalizeLabel(server.Map));
            SyncInfoLabel(GamemodeInfo, ref _activeGamemode, NormalizeLabel(server.Gamemode));
            SyncInfoLabel(ServerModeInfo, ref _activeServerMode, NormalizeLabel(server.ServerMode));
            SyncInfoLabel(
                PluginGamemodeInfo,
                ref _activePluginGamemode,
                NormalizeLabel(string.IsNullOrWhiteSpace(server.PluginGamemode) ? "none" : server.PluginGamemode));
            SyncInfoLabel(PhaseInfo, ref _activePhase, NormalizeLabel(match.Phase.ToString()));

            Round.Set(match.Round);
            ScoreCt.Set(match.ScoreCt);
            ScoreT.Set(match.ScoreT);
            BombPlanted.Set(match.BombPlanted ? 1 : 0);

            SyncPlayerMetrics(snapshot.Players);
        }
    }

    private void SyncInfoLabel(Gauge gauge, ref string? activeLabel, string newLabel)
    {
        if (string.IsNullOrEmpty(newLabel))
        {
            newLabel = "unknown";
        }

        if (activeLabel is not null && activeLabel != newLabel)
        {
            gauge.WithLabels(activeLabel).Set(0);
        }

        gauge.WithLabels(newLabel).Set(1);
        activeLabel = newLabel;
    }

    private void SyncPlayerMetrics(IReadOnlyList<PlayerState> players)
    {
        var current = new HashSet<(string Player, string SteamId)>();

        foreach (var player in players)
        {
            var playerLabel = NormalizeLabel(player.Name);
            var steamId = player.SteamId.ToString();
            var key = (playerLabel, steamId);
            current.Add(key);

            PlayerPing.WithLabels(playerLabel, steamId).Set(player.Ping);
            PlayerScore.WithLabels(playerLabel, steamId).Set(player.Score);
            PlayerConnectedSeconds.WithLabels(playerLabel, steamId).Set(player.ConnectedSeconds);
        }

        foreach (var stale in _activePlayerLabels.Where(label => !current.Contains(label)).ToList())
        {
            PlayerPing.RemoveLabelled(stale.Player, stale.SteamId);
            PlayerScore.RemoveLabelled(stale.Player, stale.SteamId);
            PlayerConnectedSeconds.RemoveLabelled(stale.Player, stale.SteamId);
        }

        _activePlayerLabels.Clear();
        foreach (var label in current)
        {
            _activePlayerLabels.Add(label);
        }
    }

    private static string NormalizeLabel(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "unknown";
        }

        return value.Trim();
    }
}
