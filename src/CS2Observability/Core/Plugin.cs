using CounterStrikeSharp.API.Core;
using CS2Observability.Core;
using CS2Observability.Events;
using CS2Observability.Http;
using CS2Observability.Integrations;
using CS2Observability.Logging;
using CS2Observability.Metrics;
using CS2Observability.State;
using CS2Observability.Models;
using Microsoft.Extensions.Logging;

namespace CS2Observability.Core;

public class CS2ObservabilityPlugin : BasePlugin
{
    public override string ModuleName => "CS2 Observability";

    public override string ModuleVersion => PluginConstants.ModuleVersion;

    private PluginConfiguration _config = new();
    private StateManager? _stateManager;
    private EventStore? _eventStore;
    private EventLogger? _eventLogger;
    private MetricRegistry? _metricRegistry;
    private PrometheusExporter? _prometheusExporter;
    private EventPublisher? _eventPublisher;
    private GameModeManagerBridge? _gameModeBridge;
    private HttpServer? _httpServer;
    private ServerStateRefresher? _stateRefresher;
    private PlayerCollector? _playerCollector;
    private MapCollector? _mapCollector;
    private RoundCollector? _roundCollector;
    private MatchCollector? _matchCollector;

    public override void Load(bool hotReload)
    {
        _config = ConfigurationLoader.Load(ModuleDirectory);

        _stateManager = new StateManager();
        _stateManager.SetOnline(true);

        _eventStore = new EventStore(_config.MaxEventHistory);
        _eventLogger = new EventLogger(_config);
        _metricRegistry = new MetricRegistry();
        _metricRegistry.SetServerOnline(true);
        _prometheusExporter = new PrometheusExporter(_metricRegistry, _stateManager);
        _eventPublisher = new EventPublisher(_eventStore, _eventLogger, _metricRegistry);
        _gameModeBridge = new GameModeManagerBridge(_config, Logger);

        _stateRefresher = new ServerStateRefresher(
            this,
            _stateManager,
            _config,
            Logger,
            _gameModeBridge,
            _eventPublisher);
        _playerCollector = new PlayerCollector(_stateManager, _eventPublisher, Logger);
        _mapCollector = new MapCollector(_stateManager, _eventPublisher, Logger, _stateRefresher);
        _roundCollector = new RoundCollector(_stateManager, _eventPublisher, Logger);
        _matchCollector = new MatchCollector(_stateManager, _eventPublisher, Logger);

        _httpServer = new HttpServer(_config, _stateManager, _eventStore, Logger, _prometheusExporter);
        _httpServer.Start();

        _playerCollector.Register(this);
        _mapCollector.Register(this);
        _roundCollector.Register(this);
        _matchCollector.Register(this);
        _stateRefresher.Start();

        Logger.LogInformation(
            "CS2Observability {Version} loaded (port {Port}, metrics {Metrics}, refresh {Refresh}s)",
            ModuleVersion,
            _config.HttpPort,
            _config.MetricsEnabled,
            _config.RefreshIntervalSeconds);
    }

    public override void OnAllPluginsLoaded(bool hotReload)
    {
        _gameModeBridge?.Initialize();
        _stateRefresher?.RefreshNow();
    }

    public override void Unload(bool hotReload)
    {
        _httpServer?.Stop();
        _stateRefresher?.Stop();
        _metricRegistry?.SetServerOnline(false);
        _stateManager?.SetOnline(false);

        Logger.LogInformation("CS2Observability unloaded");
    }
}
