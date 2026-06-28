using CounterStrikeSharp.API.Core;
using CS2Observability.Models;
using CS2Observability.State;
using Microsoft.Extensions.Logging;

namespace CS2Observability.Events;

public sealed class MatchCollector
{
    private readonly StateManager _stateManager;
    private readonly EventPublisher _events;
    private readonly ILogger _logger;

    public MatchCollector(StateManager stateManager, EventPublisher events, ILogger logger)
    {
        _stateManager = stateManager;
        _events = events;
        _logger = logger;
    }

    public void Register(BasePlugin plugin)
    {
        plugin.RegisterEventHandler<EventBombPlanted>(OnBombPlanted);
        plugin.RegisterEventHandler<EventBombDefused>(OnBombDefused);
        plugin.RegisterEventHandler<EventBombExploded>(OnBombExploded);
    }

    private HookResult OnBombPlanted(EventBombPlanted @event, GameEventInfo info)
    {
        UpdateMatch(match => match with { BombPlanted = true });

        var site = @event.Site.ToString();
        _events.Publish(new ObservabilityEvent
        {
            Event = ObservabilityEventTypes.BombPlanted,
            Timestamp = DateTimeOffset.UtcNow,
            Properties = new Dictionary<string, string> { ["site"] = site }
        });

        _logger.LogDebug("Bomb planted at site {Site}", site);
        return HookResult.Continue;
    }

    private HookResult OnBombDefused(EventBombDefused @event, GameEventInfo info)
    {
        UpdateMatch(match => match with { BombPlanted = false });

        _events.Publish(new ObservabilityEvent
        {
            Event = ObservabilityEventTypes.BombDefused,
            Timestamp = DateTimeOffset.UtcNow
        });

        return HookResult.Continue;
    }

    private HookResult OnBombExploded(EventBombExploded @event, GameEventInfo info)
    {
        UpdateMatch(match => match with { BombPlanted = false });

        _events.Publish(new ObservabilityEvent
        {
            Event = ObservabilityEventTypes.BombExploded,
            Timestamp = DateTimeOffset.UtcNow
        });

        return HookResult.Continue;
    }

    private void UpdateMatch(Func<MatchState, MatchState> mutate)
    {
        var snapshot = _stateManager.GetSnapshot();
        _stateManager.SetMatch(mutate(snapshot.Match));
    }
}
