# CS2Observability — Architecture

This document is the technical blueprint for CS2Observability. It defines system context, component layers, architecture decision records (ADRs), data flows, API and metrics previews, and deployment integration with a reference Prometheus/Grafana/Loki stack.

For product vision and goals, see [00-Vision.md](00-Vision.md).

---

## 1. System Context

CS2Observability runs as an in-process CounterStrikeSharp plugin inside the CS2 dedicated server. It exposes an HTTP server on port **9101** (configurable) that serves Prometheus metrics and JSON APIs. Structured log events are written to stdout and ingested by the existing Loki/Promtail pipeline.

### Reference Deployment

The reference deployment runs on **Debian 13** with Docker Compose at `~/monitoring/`:

| Service | URL | Purpose |
|---------|-----|---------|
| Grafana | http://mamut.in:3001 | Dashboards |
| Prometheus | http://mamut.in:9090 | Metrics storage |
| Loki | internal :3100 | Log storage |
| CS2 container | `cs2-modded-server` | Game server with CounterStrikeSharp |

### End-to-End Topology

```mermaid
flowchart TB
    subgraph cs2Host [CS2 Container cs2-modded-server]
        CSS[CounterStrikeSharp]
        Plugin[CS2Observability Plugin]
        CSS --> Plugin
        Plugin -->|":9101 /metrics"| MetricsHTTP[HTTP Server]
        Plugin -->|":9101 /status /players /events"| MetricsHTTP
        Plugin -->|structured JSON logs| DockerLogs[Container stdout]
    end

    subgraph monitoring [~/monitoring Docker Compose]
        Prom[Prometheus :9090]
        Loki[Loki :3100]
        Graf[Grafana :3001]
        Promtail[Promtail]
        cAdvisor[cAdvisor]
        NodeExp[node-exporter]
    end

    MetricsHTTP -->|scrape 15s| Prom
    DockerLogs --> Promtail --> Loki
    cAdvisor --> Prom
    NodeExp --> Prom
    Prom --> Graf
    Loki --> Graf
```

A single Grafana dashboard can combine:

- **Game state** from CS2Observability Prometheus metrics (`job="cs2"`)
- **Container resources** from cAdvisor (`name="cs2-modded-server"`)
- **Connection timeline** from Loki (`{service_name="cs2-modded-server"} | json`)

---

## 2. Component Architecture

### Internal Component Diagram

```mermaid
flowchart TB
    subgraph plugin [CS2Observability Plugin]
        Core[Core.Plugin]
        Config[Configuration]
        State[State Layer]
        Collectors[Event Collectors]
        Metrics[Metrics Layer]
        Http[HTTP Layer]
        Logger[Structured Logger]

        Core --> Config
        Collectors --> State
        State --> Metrics
        State --> Http
        Collectors --> Logger
    end

    CSS[CounterStrikeSharp API] --> Collectors
    Metrics --> Http
    Http --> PromScrape[Prometheus Scraper]
    Logger --> Loki[Loki via Promtail]
```

### Layer Responsibilities

| Layer | Responsibility | Key Types (planned) |
|-------|---------------|---------------------|
| **Core** | Plugin lifecycle, dependency wiring, configuration load/unload | `Plugin.cs`, `Configuration.cs` |
| **State** | Thread-safe in-memory snapshots of server, player, and match state | `ServerState.cs`, `PlayerState.cs`, `MatchState.cs` |
| **Events / Collectors** | CounterStrikeSharp game event handlers that update state | `PlayerCollector.cs`, `MatchCollector.cs`, `MapCollector.cs`, `RoundCollector.cs` |
| **Metrics** | Prometheus metric registration and exposition | `MetricRegistry.cs`, `PrometheusExporter.cs` |
| **Http** | REST endpoint routing and response serialization | `HttpServer.cs`, `MetricsEndpoint.cs`, `StatusEndpoint.cs`, `PlayersEndpoint.cs` |
| **Logging** | Structured JSON event output to stdout for Loki ingestion | `EventLogger.cs` |

### Data Flow Principles

1. **Collectors write, exporters read.** Event handlers update state; HTTP and Prometheus layers read snapshots. Collectors never serve HTTP directly.
2. **Single writer per state object.** Each state entity has one collector responsible for updates, preventing race conditions.
3. **Snapshots for reads.** HTTP handlers and metric scrapes receive immutable point-in-time copies, avoiding partial reads during updates.
4. **Events are dual-exported.** Significant events update both Prometheus counters and structured log lines.

---

## 3. Architecture Decision Records

### ADR-001: In-Process CounterStrikeSharp Plugin

| | |
|---|---|
| **Status** | Accepted |
| **Decision** | Implement CS2Observability as a single C# plugin running inside the CS2 server process via CounterStrikeSharp. |
| **Rationale** | Direct access to `Server.*`, `Utilities.GetPlayers()`, game events, and `CCSPlayerController` fields. Lowest latency, most complete state. |
| **Alternatives considered** | External RCON poller (incomplete state, high latency); sidecar container (no access to game APIs). |
| **Consequences** | Cannot use ASP.NET Core hosting. Must use `HttpListener` or `prometheus-net` `MetricServer`. Plugin lifecycle tied to CS2 server process. |

### ADR-002: prometheus-net for `/metrics`

| | |
|---|---|
| **Status** | Accepted |
| **Decision** | Use [prometheus-net](https://github.com/prometheus-net/prometheus-net) `MetricServer` on dedicated port **9101**. |
| **Rationale** | Battle-tested library, correct Prometheus text exposition format, works without ASP.NET Core runtime in the plugin host environment. |
| **Alternatives considered** | Hand-rolled metric text (error-prone, maintenance burden); OpenTelemetry Prometheus exporter (heavier dependency, less CSS ecosystem adoption). |
| **Consequences** | Adds `prometheus-net` NuGet dependency. MetricServer handles `/metrics` path; custom routing needed for JSON endpoints on the same port. |

### ADR-003: Separate JSON Endpoints on Same HTTP Server

| | |
|---|---|
| **Status** | Accepted |
| **Decision** | Expose `/status`, `/players`, `/events`, `/health`, and `/version` alongside `/metrics` on the same HTTP listener. |
| **Rationale** | Human and tooling access without PromQL. Optional Grafana Infinity datasource integration. Consistent with patterns used by node_exporter (text) and cAdvisor (JSON API). |
| **Alternatives considered** | Metrics-only (limits tooling); separate port for JSON (unnecessary complexity). |
| **Consequences** | Custom HTTP routing layer wraps or extends MetricServer to dispatch non-`/metrics` paths. |

### ADR-004: Structured JSON Logging for Loki

| | |
|---|---|
| **Status** | Accepted |
| **Decision** | Emit join, leave, map change, mode change, and other significant events as structured JSON log lines to stdout. |
| **Rationale** | Prometheus counters lack rich event history and context. Loki already ingests `cs2-modded-server` container logs via Promtail Docker service discovery. Structured JSON enables reliable LogQL queries. |
| **Alternatives considered** | Metrics-only event tracking (no historical detail); unstructured text logs (fragile LogQL parsing). |
| **Consequences** | Log schema must be versioned and documented. Promtail must not strip JSON structure. |

**Log format example:**

```json
{"level":"info","event":"player_join","player":"Ana","steamid":"76561198000000000","team":"CT","ts":"2026-06-27T10:15:00Z"}
```

### ADR-005: Label Cardinality Controls

| | |
|---|---|
| **Status** | Accepted |
| **Decision** | Per-player gauges (`cs2_player_ping{player="..."}`, `cs2_player_score{player="..."}`) are allowed. Unbounded per-player counter time series are not created. |
| **Rationale** | CS2 servers have a bounded player count (typically ≤ 64). Per-player gauges provide valuable dashboard data without cardinality explosion. Historical player activity belongs in Loki logs, not Prometheus. |
| **Mitigation** | Document recommended max players. Remove stale player labels on disconnect. Use logs for long-term player activity analytics. |

### ADR-006: Gamemode Detection Strategy

| | |
|---|---|
| **Status** | Accepted |
| **Decision** | Combine CounterStrikeSharp `GameRules` API with an optional integration hook for third-party gamemode plugins (e.g. GameModeManager). |
| **Rationale** | Modded servers often override vanilla game rules. The reference deployment uses GameModeManager alongside CustomVotes — vanilla API alone may not reflect the active mode. |
| **Fallback** | When no third-party plugin reports mode, derive from `GameRules` (`game_mode`, `game_type` convars). Export as `cs2_gamemode_info` metric with `mode` label. |

---

## 4. Data Flow Sequences

### 4.1 Metrics Scrape (every 15 seconds)

```mermaid
sequenceDiagram
    participant Prom as Prometheus
    participant Http as HTTP Server
    participant Exp as PrometheusExporter
    participant State as ServerState

    Prom->>Http: GET /metrics
    Http->>Exp: Collect metrics
    Exp->>State: Read snapshot
    State-->>Exp: ServerState snapshot
    Exp-->>Http: Prometheus text format
    Http-->>Prom: 200 text/plain
```

1. Prometheus scraper hits `http://<host>:9101/metrics`
2. `PrometheusExporter` reads the current `ServerState`, `PlayerState`, and `MatchState` snapshots
3. Metric values are updated in the prometheus-net registry
4. Response returned in Prometheus text exposition format

### 4.2 Player Join Event

```mermaid
sequenceDiagram
    participant CSS as CounterStrikeSharp
    participant Col as PlayerCollector
    participant State as PlayerState
    participant Met as MetricRegistry
    participant Log as EventLogger
    participant Loki as Loki via Promtail

    CSS->>Col: EventPlayerConnectFull
    Col->>Col: Copy event properties
    Col->>State: Add/update player
    Col->>Met: Update cs2_players, cs2_player_* gauges
    Col->>Log: Write JSON player_join event
    Log->>Loki: stdout → Promtail → Loki
```

1. `EventPlayerConnect` or `EventPlayerConnectFull` fires on the CSS main thread
2. `PlayerCollector` copies event properties immediately (before any deferred/async work)
3. `PlayerState` updated with player name, SteamID, team, connection timestamp
4. `MetricRegistry` updates player count gauges and per-player gauges
5. `EventLogger` writes structured JSON to stdout
6. Promtail tails the container log file and pushes to Loki

### 4.3 Periodic State Refresh (every 1 second)

Some values do not have dedicated game events (ping changes, score updates, health). A periodic timer refreshes these from live `CCSPlayerController` instances:

1. Timer fires on CSS scheduler (not blocking game thread)
2. Iterate `Utilities.GetPlayers()`, read current ping, score, health, armor
3. Update `PlayerState` entries
4. Gauges reflect latest values on next Prometheus scrape

---

## 5. CounterStrikeSharp Integration

### Key APIs

| API | Usage | Documentation |
|-----|-------|---------------|
| `Server.MapName` | Current map name | [Server](https://docs.cssharp.dev/api/CounterStrikeSharp.API.Server.html) |
| `Server.MaxPlayers` | Server slot limit | [Server](https://docs.cssharp.dev/api/CounterStrikeSharp.API.Server.html) |
| `Server.TickedTime` | Server uptime in seconds | [Server](https://docs.cssharp.dev/api/CounterStrikeSharp.API.Server.html) |
| `Server.CurrentTime` | Current game time | [Server](https://docs.cssharp.dev/api/CounterStrikeSharp.API.Server.html) |
| `Utilities.GetPlayers()` | List of connected players | [Utilities](https://docs.cssharp.dev/api/CounterStrikeSharp.API.Utilities.html) |
| `CCSPlayerController` | Per-player data | [CCSPlayerController](https://docs.cssharp.dev/api/CounterStrikeSharp.API.Core.CCSPlayerController.html) |

### Player Properties

| Property | Metric / API Field |
|----------|-------------------|
| `PlayerName` | `player` label, `/players` name field |
| `SteamID` | `/players` steamid field |
| `Team` | `team` label, `cs2_players_ct` / `cs2_players_t` |
| `Ping` | `cs2_player_ping{player="..."}` |
| `Score` | `cs2_player_score{player="..."}` |
| `Connected` | Connection state filter |
| `PlayerPawn.Value.Health` | Future: player health gauge |
| `PlayerPawn.Value.ArmorValue` | Future: player armor gauge |

### Game Events

Registered via `[GameEventHandler]` attribute or `RegisterEventHandler<T>()`:

| Event | Collector | Purpose |
|-------|-----------|---------|
| `EventPlayerConnect` | PlayerCollector | Early connection detection |
| `EventPlayerConnectFull` | PlayerCollector | Full player data available |
| `EventPlayerDisconnect` | PlayerCollector | Player leave, cleanup gauges |
| `EventPlayerTeam` | PlayerCollector | Team change |
| `EventRoundStart` | RoundCollector | Round number, phase |
| `EventRoundEnd` | RoundCollector | Round winner, scores |
| `EventRoundFreezeEnd` | RoundCollector | Freeze time ended |
| `EventBombPlanted` | MatchCollector | Bomb planted flag |
| `EventBombDefused` | MatchCollector | Bomb defused |
| `EventGameNewmap` | MapCollector | Map change detection |

Full event reference will be documented in `references/events.md` (planned).

### Critical Constraint: Event Lifetime

CounterStrikeSharp `GameEvent` instances and their properties **cease to exist** after the event handler returns. Properties must be copied to local variables before calling `Server.NextFrame()`, timers, or any async/deferred work.

```csharp
[GameEventHandler]
public HookResult OnPlayerConnect(EventPlayerConnectFull @event, GameEventInfo info)
{
    if (!@event.Userid.IsValid) return HookResult.Continue;

    // Copy properties BEFORE any deferred work
    var name = @event.Userid.PlayerName;
    var steamId = @event.Userid.SteamID;
    var team = @event.Userid.Team;

    _playerCollector.HandleConnect(name, steamId, team);
    return HookResult.Continue;
}
```

See [CounterStrikeSharp Game Events documentation](https://docs.cssharp.dev/docs/features/game-events.html).

---

## 6. HTTP API Surface (Preview)

Full specification will be documented in [06-HTTP-API.md](06-HTTP-API.md) (planned).

| Endpoint | Method | Content-Type | Purpose |
|----------|--------|--------------|---------|
| `/health` | GET | `application/json` | Liveness probe — returns 200 if plugin is loaded and HTTP server is running |
| `/metrics` | GET | `text/plain; version=0.0.4` | Prometheus scrape endpoint |
| `/status` | GET | `application/json` | Full server snapshot (map, mode, players, round, scores) |
| `/players` | GET | `application/json` | Array of connected players |
| `/events` | GET | `application/json` | Recent events ring buffer (last N events) |
| `/version` | GET | `application/json` | Plugin version and CounterStrikeSharp API version |

### Example: `GET /players`

```json
[
  {
    "steamid": "76561198000000000",
    "name": "Ana",
    "team": "CT",
    "score": 18,
    "ping": 21,
    "connectedFor": 542
  }
]
```

### Example: `GET /status`

```json
{
  "online": true,
  "hostname": "My CS2 Server",
  "map": "de_mirage",
  "gamemode": "competitive",
  "players": 7,
  "maxPlayers": 24,
  "bots": 2,
  "round": 11,
  "scoreCt": 6,
  "scoreT": 5,
  "uptime": 3600
}
```

---

## 7. Prometheus Metrics Catalog (Preview)

Full specification will be documented in [07-Prometheus.md](07-Prometheus.md). All metrics use the `cs2_` prefix per [Prometheus naming conventions](https://prometheus.io/docs/practices/naming/).

### Server Metrics

| Metric | Type | Labels | Description |
|--------|------|--------|-------------|
| `cs2_server_up` | Gauge | — | 1 if server is running and plugin is loaded |
| `cs2_server_uptime_seconds` | Gauge | — | Server uptime in seconds |
| `cs2_map_info` | Gauge | `map` | 1 for the current map (info-style metric) |
| `cs2_gamemode_info` | Gauge | `mode` | 1 for the current gamemode |
| `cs2_tickrate` | Gauge | — | Server tickrate |
| `cs2_max_players` | Gauge | — | Maximum player slots |

### Player Metrics

| Metric | Type | Labels | Description |
|--------|------|--------|-------------|
| `cs2_players` | Gauge | — | Total connected players (excluding spectators) |
| `cs2_players_ct` | Gauge | — | Connected Counter-Terrorist players |
| `cs2_players_t` | Gauge | — | Connected Terrorist players |
| `cs2_bots` | Gauge | — | Connected bot count |
| `cs2_player_ping` | Gauge | `player`, `steamid` | Per-player ping in ms |
| `cs2_player_score` | Gauge | `player`, `steamid` | Per-player score |
| `cs2_player_connected_seconds` | Gauge | `player`, `steamid` | Seconds since player connected |

### Match Metrics

| Metric | Type | Labels | Description |
|--------|------|--------|-------------|
| `cs2_round` | Gauge | — | Current round number |
| `cs2_score_ct` | Gauge | — | Counter-Terrorist team score |
| `cs2_score_t` | Gauge | — | Terrorist team score |
| `cs2_bomb_planted` | Gauge | — | 1 if bomb is currently planted |
| `cs2_phase_info` | Gauge | `phase` | 1 for current match phase (warmup, live, freeze, halftime) |

### Event Counters

| Metric | Type | Labels | Description |
|--------|------|--------|-------------|
| `cs2_player_joins_total` | Counter | — | Total player connections since plugin load |
| `cs2_player_disconnects_total` | Counter | — | Total player disconnections since plugin load |
| `cs2_map_changes_total` | Counter | `map` | Total map changes |

---

## 8. Deployment Topology

### Port Mapping

The plugin HTTP server binds to `0.0.0.0:9101` inside the CS2 container (configurable). Expose via Docker port mapping:

```yaml
# docker-compose.yml (CS2 server service excerpt)
services:
  cs2-modded-server:
    ports:
      - "9101:9101"   # CS2Observability metrics/API
```

For security, the plugin configuration default binds to `127.0.0.1` — Docker port mapping then controls external access.

### Prometheus Scrape Configuration

Add to `~/monitoring/prometheus/prometheus.yml`:

```yaml
scrape_configs:
  # ... existing jobs: prometheus, node, cadvisor ...

  - job_name: 'cs2'
    scrape_interval: 15s
    static_configs:
      - targets: ['host.docker.internal:9101']
        labels:
          instance: 'cs2-modded-server'
```

Alternative targets depending on network setup:

- `172.17.0.1:9101` — Docker bridge gateway IP
- `<host-ip>:9101` — Host machine IP if Prometheus runs on the same host outside Docker

Reload Prometheus after config change:

```bash
cd ~/monitoring && docker compose kill -s SIGHUP prometheus
```

### Loki Integration

Promtail already discovers the `cs2-modded-server` container via Docker service discovery. Once CS2Observability emits structured JSON logs, query with LogQL:

```logql
# All structured events from CS2Observability
{service_name="cs2-modded-server"} | json | event != ""

# Player joins
{service_name="cs2-modded-server"} | json | event="player_join"

# Player leaves
{service_name="cs2-modded-server"} | json | event="player_disconnect"

# Map changes
{service_name="cs2-modded-server"} | json | event="map_change"
```

### Grafana Dashboard Variables

| Variable | Source | Example Value |
|----------|--------|---------------|
| `$datasource` | Prometheus | Prometheus |
| `$loki` | Loki | Loki |
| `$job` | Prometheus label | `cs2` |
| `$container` | cAdvisor label | `cs2-modded-server` |
| `$service_name` | Loki label | `cs2-modded-server` |

### Combined Dashboard Layout

A unified CS2 dashboard combines three data sources:

1. **Prometheus (`job="cs2"`)** — Map, gamemode, player count, player table, round, scores
2. **Prometheus (cAdvisor)** — `rate(container_cpu_usage_seconds_total{name="cs2-modded-server"}[5m])`, memory, network
3. **Loki (`service_name="cs2-modded-server"`)** — Connection timeline, map change history

---

## 9. Security Considerations

| Topic | Approach |
|-------|----------|
| **Bind address** | Default `127.0.0.1`; expose externally only via Docker port mapping or firewall rules |
| **Authentication** | None in v1.0 — documented as known limitation. Recommend network isolation (metrics port not publicly accessible) |
| **RCON credentials** | Never exposed via API or metrics |
| **Player data** | SteamID64 exported in metrics labels and JSON API — document privacy implications for public dashboards |
| **Denial of service** | HTTP server serves pre-computed snapshots; no expensive computation per request |

---

## 10. Performance and Threading

| Constraint | Strategy |
|------------|----------|
| CSS main thread | Event handlers do no blocking I/O, no network calls, no file I/O |
| HTTP serving | Runs on thread pool; reads immutable state snapshots |
| State updates | Lock-free or low-contention structures where possible; short-held locks otherwise |
| Periodic refresh | 1-second timer for ping/score/health updates via `AddTimer()` |
| Metric scrape | prometheus-net registry updated on scrape or on state change (TBD in implementation) |
| Target overhead | < 1ms per server tick |

---

## 11. Future Project Structure

Implementation begins in Phase 1. Planned layout:

```
CS2Observability/
├── README.md
├── LICENSE
├── docs/
├── src/
│   └── CS2Observability/
│       ├── Core/
│       │   ├── Plugin.cs
│       │   └── Configuration.cs
│       ├── State/
│       │   ├── ServerState.cs
│       │   ├── PlayerState.cs
│       │   └── MatchState.cs
│       ├── Events/
│       │   ├── PlayerCollector.cs
│       │   ├── MatchCollector.cs
│       │   ├── MapCollector.cs
│       │   └── RoundCollector.cs
│       ├── Metrics/
│       │   ├── MetricRegistry.cs
│       │   └── PrometheusExporter.cs
│       ├── Http/
│       │   ├── HttpServer.cs
│       │   ├── MetricsEndpoint.cs
│       │   ├── StatusEndpoint.cs
│       │   └── PlayersEndpoint.cs
│       ├── Models/
│       └── Utils/
├── tests/
├── dashboards/
├── docker/
└── examples/
```

Detailed module boundaries and naming conventions are documented in [03-Project-Structure.md](03-Project-Structure.md).

---

## 12. References

| Topic | URL |
|-------|-----|
| CounterStrikeSharp | https://github.com/roflmuffin/CounterStrikeSharp |
| CSS API Documentation | https://docs.cssharp.dev/ |
| CSS Game Events | https://docs.cssharp.dev/docs/features/game-events.html |
| prometheus-net | https://github.com/prometheus-net/prometheus-net |
| Prometheus Naming | https://prometheus.io/docs/practices/naming/ |
| Prometheus Metric Types | https://prometheus.io/docs/concepts/metric_types/ |
| Grafana Dashboards | https://grafana.com/docs/grafana/latest/dashboards/ |
| LogQL | https://grafana.com/docs/loki/latest/query/ |

---

## Further Reading

- [00-Vision.md](00-Vision.md) — Product vision, goals, and principles
- [README.md](../README.md) — Project overview and quick start
- [Documentation Index](README.md) — Full documentation catalog
