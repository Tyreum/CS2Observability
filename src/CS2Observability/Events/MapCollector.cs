using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CS2Observability.Models;
using CS2Observability.State;
using Microsoft.Extensions.Logging;

namespace CS2Observability.Events;

public sealed class MapCollector
{
    private readonly StateManager _stateManager;
    private readonly EventPublisher _events;
    private readonly ServerStateRefresher? _stateRefresher;
    private readonly ILogger _logger;

    public MapCollector(
        StateManager stateManager,
        EventPublisher events,
        ILogger logger,
        ServerStateRefresher? stateRefresher = null)
    {
        _stateManager = stateManager;
        _events = events;
        _logger = logger;
        _stateRefresher = stateRefresher;
    }

    public void Register(BasePlugin plugin)
    {
        plugin.RegisterEventHandler<EventGameNewmap>(OnGameNewmap);
    }

    private HookResult OnGameNewmap(EventGameNewmap @event, GameEventInfo info)
    {
        var mapName = Server.MapName ?? string.Empty;
        var previousMap = _stateManager.GetSnapshot().Server.Map;

        _logger.LogInformation("Map changed to {Map}", mapName);

        var snapshot = _stateManager.GetSnapshot();
        _stateManager.SetServer(snapshot.Server with { Map = mapName });

        _events.Publish(new ObservabilityEvent
        {
            Event = ObservabilityEventTypes.MapChange,
            Timestamp = DateTimeOffset.UtcNow,
            Properties = new Dictionary<string, string>
            {
                ["map"] = mapName,
                ["previousMap"] = previousMap
            }
        });

        _stateRefresher?.RefreshNow();
        return HookResult.Continue;
    }
}
