using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Cvars;
using CS2Observability.Core;
using CS2Observability.Integrations;
using CS2Observability.Models;
using CS2Observability.State;
using CS2Observability.Utils;
using Microsoft.Extensions.Logging;
using CsTeam = CS2Observability.Models.CsTeam;

namespace CS2Observability.Events;

public sealed class ServerStateRefresher
{
    private readonly BasePlugin _plugin;
    private readonly StateManager _stateManager;
    private readonly PluginConfiguration _config;
    private readonly GameModeManagerBridge? _gameModeBridge;
    private readonly EventPublisher? _eventPublisher;
    private readonly ILogger _logger;
    private CounterStrikeSharp.API.Modules.Timers.Timer? _timer;
    private string? _lastPluginGamemode;

    public ServerStateRefresher(
        BasePlugin plugin,
        StateManager stateManager,
        PluginConfiguration config,
        ILogger logger,
        GameModeManagerBridge? gameModeBridge = null,
        EventPublisher? eventPublisher = null)
    {
        _plugin = plugin;
        _stateManager = stateManager;
        _config = config;
        _logger = logger;
        _gameModeBridge = gameModeBridge;
        _eventPublisher = eventPublisher;
    }

    public void Start()
    {
        // Do not refresh immediately — globals are not ready during plugin load.
        _timer = _plugin.AddTimer(
            _config.RefreshIntervalSeconds,
            Refresh,
            CounterStrikeSharp.API.Modules.Timers.TimerFlags.REPEAT);
    }

    public void Stop()
    {
        _timer?.Kill();
        _timer = null;
    }

    /// <summary>
    /// Trigger an immediate refresh (e.g. on map start). Safe to call before the game is ready.
    /// </summary>
    public void RefreshNow()
    {
        Refresh();
    }

    private void Refresh()
    {
        if (!ServerReadiness.IsGameReady())
        {
            return;
        }

        try
        {
            var players = BuildPlayerStates();
            var gameRules = GameRulesHelper.GetGameRules();
            var (scoreCt, scoreT) = GameRulesHelper.GetTeamScores();
            var serverMode = GamemodeResolver.ResolveServerMode();
            var pluginGamemode = GamemodeResolver.ResolvePluginGamemode(_gameModeBridge);
            var nonSpectators = players.Where(p => p.Team is not CsTeam.Spectator).ToList();

            PublishGamemodeChangeIfNeeded(serverMode, pluginGamemode);

            _stateManager.SetServer(new ServerState
            {
                Online = true,
                Hostname = ConVar.Find("hostname")?.StringValue ?? string.Empty,
                Map = Server.MapName ?? string.Empty,
                ServerMode = serverMode,
                PluginGamemode = pluginGamemode,
                MaxPlayers = Server.MaxPlayers,
                PlayerCount = nonSpectators.Count(p => !p.IsBot),
                BotCount = nonSpectators.Count(p => p.IsBot),
                UptimeSeconds = Server.TickedTime,
                Tickrate = ResolveTickrate()
            });

            _stateManager.SetMatch(new MatchState
            {
                Round = gameRules?.TotalRoundsPlayed ?? 0,
                ScoreCt = scoreCt,
                ScoreT = scoreT,
                Phase = ResolvePhase(gameRules),
                BombPlanted = gameRules?.BombPlanted ?? false
            });

            _stateManager.ReplacePlayers(players);
        }
        catch (NativeException ex)
        {
            _logger.LogDebug(ex, "Server not ready for state refresh yet");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to refresh server state");
        }
    }

    private static List<PlayerState> BuildPlayerStates()
    {
        var now = DateTimeOffset.UtcNow;
        var result = new List<PlayerState>();

        foreach (var controller in Utilities.GetPlayers())
        {
            if (controller is null || !controller.IsValid)
            {
                continue;
            }

            var steamId = controller.SteamID;
            if (steamId == 0)
            {
                steamId = (ulong)(controller.UserId ?? 0);
            }

            if (steamId == 0)
            {
                continue;
            }

            result.Add(new PlayerState
            {
                SteamId = steamId,
                Name = controller.PlayerName ?? string.Empty,
                Team = PlayerIdentity.MapTeam(controller.Team),
                Ping = (int)controller.Ping,
                Score = controller.Score,
                ConnectedAt = now,
                ConnectedSeconds = 0,
                IsBot = controller.IsBot
            });
        }

        return result;
    }

    private void PublishGamemodeChangeIfNeeded(string serverMode, string pluginGamemode)
    {
        if (_eventPublisher is null)
        {
            _lastPluginGamemode = pluginGamemode;
            return;
        }

        var previous = _lastPluginGamemode;
        _lastPluginGamemode = pluginGamemode;

        if (previous is null || string.Equals(previous, pluginGamemode, StringComparison.Ordinal))
        {
            return;
        }

        _eventPublisher.Publish(new ObservabilityEvent
        {
            Event = ObservabilityEventTypes.GamemodeChange,
            Timestamp = DateTimeOffset.UtcNow,
            Properties = new Dictionary<string, string>
            {
                ["serverMode"] = serverMode,
                ["pluginGamemode"] = pluginGamemode,
                ["previousPluginGamemode"] = previous
            }
        });

        _logger.LogInformation(
            "Plugin gamemode changed from {Previous} to {Current} (server mode {ServerMode})",
            string.IsNullOrEmpty(previous) ? "(none)" : previous,
            string.IsNullOrEmpty(pluginGamemode) ? "(none)" : pluginGamemode,
            serverMode);
    }

    private static MatchPhase ResolvePhase(CCSGameRules? rules)
    {
        if (rules is null)
        {
            return MatchPhase.Unknown;
        }

        if (rules.WarmupPeriod)
        {
            return MatchPhase.Warmup;
        }

        if (rules.FreezePeriod)
        {
            return MatchPhase.Freeze;
        }

        return MatchPhase.Live;
    }

    private static int ResolveTickrate()
    {
        var tickInterval = ConVar.Find("sv_maxupdaterate")?.GetPrimitiveValue<int>();
        return tickInterval is > 0 ? tickInterval.Value : 128;
    }
}
