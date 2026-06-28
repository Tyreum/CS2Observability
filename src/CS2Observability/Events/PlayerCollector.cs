using CounterStrikeSharp.API.Core;
using CS2Observability.Models;
using CS2Observability.State;
using CS2Observability.Utils;
using Microsoft.Extensions.Logging;
using CsTeam = CS2Observability.Models.CsTeam;

namespace CS2Observability.Events;

public sealed class PlayerCollector
{
    private readonly StateManager _stateManager;
    private readonly EventPublisher _events;
    private readonly ILogger _logger;

    public PlayerCollector(StateManager stateManager, EventPublisher events, ILogger logger)
    {
        _stateManager = stateManager;
        _events = events;
        _logger = logger;
    }

    public void Register(BasePlugin plugin)
    {
        plugin.RegisterEventHandler<EventPlayerConnectFull>(OnPlayerConnectFull);
        plugin.RegisterEventHandler<EventPlayerDisconnect>(OnPlayerDisconnect);
        plugin.RegisterEventHandler<EventPlayerTeam>(OnPlayerTeam);
    }

    private HookResult OnPlayerConnectFull(EventPlayerConnectFull @event, GameEventInfo info)
    {
        if (@event.Userid is not { IsValid: true } controller)
        {
            return HookResult.Continue;
        }

        var steamId = PlayerIdentity.ResolveSteamId(controller);
        if (steamId == 0)
        {
            return HookResult.Continue;
        }

        var name = controller.PlayerName ?? string.Empty;
        var team = PlayerIdentity.MapTeam(controller.Team);
        var now = DateTimeOffset.UtcNow;

        _stateManager.UpsertPlayer(new PlayerState
        {
            SteamId = steamId,
            Name = name,
            Team = team,
            Ping = (int)controller.Ping,
            Score = controller.Score,
            ConnectedAt = now,
            ConnectedSeconds = 0,
            IsBot = controller.IsBot
        });

        _events.Publish(new ObservabilityEvent
        {
            Event = ObservabilityEventTypes.PlayerJoin,
            Timestamp = now,
            Properties = new Dictionary<string, string>
            {
                ["player"] = name,
                ["steamid"] = steamId.ToString(),
                ["team"] = PlayerIdentity.TeamLabel(team),
                ["isBot"] = controller.IsBot.ToString().ToLowerInvariant()
            }
        });

        _logger.LogInformation("Player joined: {Name} ({SteamId})", name, steamId);
        return HookResult.Continue;
    }

    private HookResult OnPlayerDisconnect(EventPlayerDisconnect @event, GameEventInfo info)
    {
        if (@event.Userid is not { IsValid: true } controller)
        {
            return HookResult.Continue;
        }

        var steamId = PlayerIdentity.ResolveSteamId(controller);
        if (steamId == 0)
        {
            return HookResult.Continue;
        }

        var name = controller.PlayerName ?? string.Empty;
        var team = PlayerIdentity.MapTeam(controller.Team);
        var snapshot = _stateManager.GetSnapshot();
        var connectedSeconds = snapshot.Players
            .FirstOrDefault(p => p.SteamId == steamId)
            ?.ConnectedSeconds ?? 0;

        _stateManager.RemovePlayer(steamId);

        _events.Publish(new ObservabilityEvent
        {
            Event = ObservabilityEventTypes.PlayerDisconnect,
            Timestamp = DateTimeOffset.UtcNow,
            Properties = new Dictionary<string, string>
            {
                ["player"] = name,
                ["steamid"] = steamId.ToString(),
                ["team"] = PlayerIdentity.TeamLabel(team),
                ["connectedFor"] = ((int)connectedSeconds).ToString()
            }
        });

        _logger.LogInformation("Player disconnected: {Name} ({SteamId})", name, steamId);
        return HookResult.Continue;
    }

    private HookResult OnPlayerTeam(EventPlayerTeam @event, GameEventInfo info)
    {
        if (@event.Userid is not { IsValid: true } controller)
        {
            return HookResult.Continue;
        }

        var steamId = PlayerIdentity.ResolveSteamId(controller);
        if (steamId == 0)
        {
            return HookResult.Continue;
        }

        var name = controller.PlayerName ?? string.Empty;
        var team = PlayerIdentity.MapTeam((CounterStrikeSharp.API.Modules.Utils.CsTeam)@event.Team);

        var snapshot = _stateManager.GetSnapshot();
        var existing = snapshot.Players.FirstOrDefault(p => p.SteamId == steamId);
        if (existing is not null)
        {
            _stateManager.UpsertPlayer(existing with { Team = team });
        }

        _events.Publish(new ObservabilityEvent
        {
            Event = ObservabilityEventTypes.PlayerTeamChange,
            Timestamp = DateTimeOffset.UtcNow,
            Properties = new Dictionary<string, string>
            {
                ["player"] = name,
                ["steamid"] = steamId.ToString(),
                ["team"] = PlayerIdentity.TeamLabel(team)
            }
        });

        return HookResult.Continue;
    }
}
