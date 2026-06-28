using CS2Observability.State;
using PromMetrics = global::Prometheus.Metrics;

namespace CS2Observability.Metrics;

public sealed class PrometheusExporter
{
    private readonly MetricRegistry _registry;
    private readonly StateManager _stateManager;

    public PrometheusExporter(MetricRegistry registry, StateManager stateManager)
    {
        _registry = registry;
        _stateManager = stateManager;
    }

    public async Task WriteMetricsAsync(Stream outputStream, CancellationToken cancellationToken = default)
    {
        var snapshot = _stateManager.GetSnapshot();
        _registry.SyncFromSnapshot(snapshot);
        await PromMetrics.DefaultRegistry.CollectAndExportAsTextAsync(outputStream, cancellationToken);
    }
}
