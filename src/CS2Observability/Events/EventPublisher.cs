using CS2Observability.Logging;
using CS2Observability.Metrics;
using CS2Observability.Models;
using CS2Observability.State;

namespace CS2Observability.Events;

public sealed class EventPublisher
{
    private readonly EventStore _eventStore;
    private readonly EventLogger _eventLogger;
    private readonly MetricRegistry? _metricRegistry;

    public EventPublisher(EventStore eventStore, EventLogger eventLogger, MetricRegistry? metricRegistry = null)
    {
        _eventStore = eventStore;
        _eventLogger = eventLogger;
        _metricRegistry = metricRegistry;
    }

    public void Publish(ObservabilityEvent observabilityEvent)
    {
        _eventStore.Add(observabilityEvent);
        _eventLogger.Log(observabilityEvent);
        _metricRegistry?.RecordEvent(observabilityEvent);
    }
}
