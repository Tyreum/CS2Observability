using CounterStrikeSharp.API.Core;
using CS2Observability.Models;
using CS2Observability.State;
using CS2Observability.Utils;
using Microsoft.Extensions.Logging;

namespace CS2Observability.Events;

public sealed class RoundCollector
{
    private readonly StateManager _stateManager;
    private readonly EventPublisher _events;
    private readonly ILogger _logger;

    public RoundCollector(StateManager stateManager, EventPublisher events, ILogger logger)
    {
        _stateManager = stateManager;
        _events = events;
        _logger = logger;
    }

    public void Register(BasePlugin plugin)
    {
        plugin.RegisterEventHandler<EventRoundStart>(OnRoundStart);
        plugin.RegisterEventHandler<EventRoundEnd>(OnRoundEnd);
        plugin.RegisterEventHandler<EventRoundFreezeEnd>(OnRoundFreezeEnd);
    }

    private HookResult OnRoundStart(EventRoundStart @event, GameEventInfo info)
    {
        var round = GameRulesHelper.GetCurrentRound();
        UpdateMatch(match => match with
        {
            Round = round,
            Phase = MatchPhase.Live
        });

        _events.Publish(new ObservabilityEvent
        {
            Event = ObservabilityEventTypes.RoundStart,
            Timestamp = DateTimeOffset.UtcNow,
            Properties = new Dictionary<string, string>
            {
                ["round"] = round.ToString(),
                ["timelimit"] = @event.Timelimit.ToString()
            }
        });

        _logger.LogDebug("Round {Round} started", round);
        return HookResult.Continue;
    }

    private HookResult OnRoundEnd(EventRoundEnd @event, GameEventInfo info)
    {
        var winner = @event.Winner;
        var reason = @event.Reason;
        var round = GameRulesHelper.GetCurrentRound();

        UpdateMatch(match => match with
        {
            Round = round,
            BombPlanted = false
        });

        _events.Publish(new ObservabilityEvent
        {
            Event = ObservabilityEventTypes.RoundEnd,
            Timestamp = DateTimeOffset.UtcNow,
            Properties = new Dictionary<string, string>
            {
                ["round"] = round.ToString(),
                ["winner"] = winner.ToString(),
                ["reason"] = reason.ToString()
            }
        });

        return HookResult.Continue;
    }

    private HookResult OnRoundFreezeEnd(EventRoundFreezeEnd @event, GameEventInfo info)
    {
        UpdateMatch(match => match with { Phase = MatchPhase.Live });
        return HookResult.Continue;
    }

    private void UpdateMatch(Func<MatchState, MatchState> mutate)
    {
        var snapshot = _stateManager.GetSnapshot();
        _stateManager.SetMatch(mutate(snapshot.Match));
    }
}
