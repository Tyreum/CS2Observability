# CS2Observability

**Prometheus & Grafana observability plugin for CounterStrikeSharp.**

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-8.0-512bd4)](https://dotnet.microsoft.com/)
[![Release](https://img.shields.io/badge/release-1.0.0-blue)](CHANGELOG.md)

CS2Observability is a CounterStrikeSharp plugin that exposes Counter-Strike 2 server state — map, gamemode, players, scores, rounds — as Prometheus metrics, JSON HTTP APIs, and structured logs for Grafana dashboards.

Think of it as **node_exporter for CS2 servers**.

---

## The Problem

If you run a CS2 server in Docker with Prometheus, Grafana, and Loki, you can already monitor:

- Container CPU, memory, and network (cAdvisor)
- Host system health (node-exporter)
- Container stdout logs (Promtail → Loki)

But you **cannot** answer:

- What gamemode is active right now?
- How many players are connected?
- Who joined recently?
- What map is running and what round are we on?

These are **game state** values. They are not exposed by Docker metrics or unstructured container logs. Parsing CS2 console output is fragile and dominated by plugin startup noise on modded servers.

## The Solution

CS2Observability runs inside your CS2 server as a CounterStrikeSharp plugin and exports:

| Output | Format | Consumer |
|--------|--------|----------|
| `/metrics` | Prometheus text exposition | Prometheus → Grafana |
| `/status`, `/players`, `/events` | JSON HTTP API | Scripts, tooling, Grafana Infinity |
| Structured event logs | JSON lines to stdout | Promtail → Loki → Grafana |

---

## Architecture

```mermaid
flowchart TB
    subgraph cs2Host [CS2 Container]
        CSS[CounterStrikeSharp]
        Plugin[CS2Observability]
        CSS --> Plugin
        Plugin -->|":9101"| HTTP[HTTP Server]
        Plugin -->|JSON logs| Logs[stdout]
    end

    subgraph monitoring [Monitoring Stack]
        Prom[Prometheus]
        Loki[Loki]
        Graf[Grafana]
        Promtail[Promtail]
        cAdvisor[cAdvisor]
    end

    HTTP -->|/metrics| Prom
    Logs --> Promtail --> Loki
    cAdvisor --> Prom
    Prom --> Graf
    Loki --> Graf
```

For detailed design, ADRs, and data flows, see [docs/01-Architecture.md](docs/01-Architecture.md).

---

## Features

> **Status:** v1.0.0 — production release. See [CHANGELOG.md](CHANGELOG.md).

### Server

- Uptime, hostname, tickrate *(implemented)*
- Current map and gamemode *(implemented — vanilla server mode + GameModeManager plugin mode)*
- Max players *(implemented)*
- Workshop map, VAC status, password protection *(planned)*

### Players

- Current player count (total, CT, T, bots) *(implemented)*
- Per-player name, SteamID64, ping, score, team *(implemented)*
- Connection duration *(partial — refresh-based)*
- Alive/dead status, health, armor *(planned)*

### Match

- Round number and phase *(implemented — basic)*
- CT and T scores *(implemented — from round results)*
- Bomb planted status *(implemented)*
- Remaining round time *(planned)*

### History

- Player joins and disconnects (structured logs → Loki) *(implemented)*
- Map and gamemode changes *(map changes implemented)*
- Round and bomb events *(implemented)*
- Server restart events *(planned)*

### API

- `GET /health`, `/status`, `/players`, `/events`, `/version` *(implemented)*
- `GET /metrics` — Prometheus scrape endpoint *(implemented)*

### Performance

- Prometheus metrics export *(implemented)*
- Grafana dashboard (`dashboards/cs2-observability.json`) *(implemented)*
- Container CPU/RAM/network via cAdvisor panels on dashboard *(implemented)*

---

## Quick Start

### 1. Build the Plugin

```bash
git clone https://github.com/YOUR_USER/CS2Observability.git
cd CS2Observability
dotnet build -c Release
```

Copy the build output to your CounterStrikeSharp plugins directory:

```
csgo/addons/counterstrikesharp/plugins/CS2Observability/
├── CS2Observability.dll
├── CS2Observability.deps.json
├── Prometheus.NetStandard.dll              ← prometheus-net
├── Microsoft.Extensions.ObjectPool.dll     ← prometheus-net dependency
├── Microsoft.Extensions.Http.dll           ← prometheus-net dependency
├── CS2Observability.pdb
└── CS2Observability.json
```

Build output path: `src/CS2Observability/bin/Release/net8.0/`

### 2. Configure

Edit `CS2Observability.json`:

```json
{
  "HttpPort": 9101,
  "HttpBindAddress": "*",
  "MetricsEnabled": true,
  "StructuredLoggingEnabled": true,
  "UseGameModeManager": true,
  "RefreshIntervalSeconds": 1,
  "MaxEventHistory": 100
}
```

If running in Docker, expose the port:

```yaml
ports:
  - "9101:9101"
```

### 3. Add Prometheus Scrape Job

Add to your Prometheus configuration:

```yaml
scrape_configs:
  - job_name: 'cs2'
    scrape_interval: 15s
    static_configs:
      - targets: ['172.26.0.1:9101']   # Docker bridge gateway on your host
        labels:
          instance: 'cs2-modded-server'
```

See [examples/prometheus-scrape.yml](examples/prometheus-scrape.yml) for other target options.

Reload Prometheus:

```bash
docker compose kill -s SIGHUP prometheus
```

Verify metrics:

```bash
curl http://localhost:9101/metrics | head -20
```

### 4. Import Grafana Dashboard

1. Open Grafana → **Dashboards** → **Import**
2. Upload [dashboards/cs2-observability.json](dashboards/cs2-observability.json)
3. Select your Prometheus and Loki datasources
4. Confirm variables: `job=cs2`, `instance=cs2-modded-server`, `service_name=cs2-modded-server`

Full import guide: [docs/08-Grafana.md](docs/08-Grafana.md)

Dashboard rows:

- **Server Overview** — map, gamemode, player count, uptime
- **Players** — live table, join/disconnect rate
- **Match** — scores, bomb status, phase
- **Performance** — container CPU and memory (cAdvisor)
- **Events** — structured logs from Loki

### 5. Query Logs in Loki

Once structured logging is enabled:

```logql
{service_name="cs2-modded-server"} | json | event="player_join"
```

---

## Integration with Existing Monitoring

CS2Observability is designed to complement — not replace — your existing observability stack.

| Existing Component | Role | Combined With CS2Observability |
|--------------------|------|-------------------------------|
| **cAdvisor** | Container CPU/RAM/network | Game panels + resource panels on one dashboard |
| **node-exporter** | Host system metrics | Server health alongside game health |
| **Loki + Promtail** | Container log aggregation | Structured game events alongside application logs |
| **Grafana** | Visualization | Unified CS2 dashboard with metrics and logs |

Example reference deployment: Prometheus at `:9090`, Grafana at `:3001`, CS2 container named `cs2-modded-server`.

---

## HTTP API

| Endpoint | Description |
|----------|-------------|
| `GET /health` | Liveness probe |
| `GET /metrics` | Prometheus scrape endpoint |
| `GET /status` | Server snapshot (map, mode, players, round) |
| `GET /players` | Connected players array |
| `GET /events` | Recent events ring buffer |
| `GET /version` | Plugin and API version |

See [docs/01-Architecture.md](docs/01-Architecture.md) for request/response examples.

---

## Prometheus Metrics Preview

All metrics use the `cs2_` prefix:

```
cs2_server_up 1
cs2_players 7
cs2_players_ct 3
cs2_players_t 4
cs2_round 11
cs2_map_info{map="de_mirage"} 1
cs2_gamemode_info{mode="competitive"} 1
cs2_player_ping{player="Ana",steamid="76561198000000000"} 22
cs2_player_score{player="Ana",steamid="76561198000000000"} 17
```

Full metric catalog: [docs/07-Prometheus.md](docs/07-Prometheus.md).

---

## Documentation

| Document | Status | Description |
|----------|--------|-------------|
| [docs/00-Vision.md](docs/00-Vision.md) | **Complete** | Vision, goals, principles |
| [docs/01-Architecture.md](docs/01-Architecture.md) | **Complete** | System design, ADRs, integration |
| [docs/02-Roadmap.md](docs/02-Roadmap.md) | **Complete** | Development milestones |
| [docs/03-Project-Structure.md](docs/03-Project-Structure.md) | **Complete** | Repository layout |
| [docs/04-Server-State.md](docs/04-Server-State.md) | **Complete** | State models |
| [docs/05-Collectors.md](docs/05-Collectors.md) | **Complete** | Event collectors, structured logs |
| [docs/06-HTTP-API.md](docs/06-HTTP-API.md) | **Complete** | REST API specification |
| [docs/07-Prometheus.md](docs/07-Prometheus.md) | **Complete** | Full metrics catalog |
| [docs/08-Grafana.md](docs/08-Grafana.md) | **Complete** | Dashboard import guide |
| [docs/09-Configuration.md](docs/09-Configuration.md) | **Complete** | Plugin configuration |
| [docs/10-Testing.md](docs/10-Testing.md) | **Complete** | Testing strategy |
| [docs/11-CI.md](docs/11-CI.md) | **Complete** | CI workflow |
| [docs/12-Releases.md](docs/12-Releases.md) | **Complete** | Release packaging |

Full index: [docs/README.md](docs/README.md) · [CONTRIBUTING.md](CONTRIBUTING.md) · [docker/README.md](docker/README.md)

---

## Development Status

| Phase | Focus | Status |
|-------|-------|--------|
| 0–5 | Foundation through Grafana | **Complete** |
| 6 | Release (CI, docs, packaging) | **Complete** |

**Current version:** 1.0.0

---

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). Run tests before submitting a PR:

```bash
dotnet test CS2Observability.sln -c Release
```

Please read the [Vision](docs/00-Vision.md) and [Architecture](docs/01-Architecture.md) documents before submitting changes.

---

## License

This project is licensed under the [MIT License](LICENSE).

---

## References

- [CounterStrikeSharp](https://github.com/roflmuffin/CounterStrikeSharp)
- [CounterStrikeSharp API Docs](https://docs.cssharp.dev/)
- [CounterStrikeSharp Game Events](https://docs.cssharp.dev/docs/features/game-events.html)
- [prometheus-net](https://github.com/prometheus-net/prometheus-net)
- [Prometheus Naming Conventions](https://prometheus.io/docs/practices/naming/)
- [Grafana Dashboard Docs](https://grafana.com/docs/grafana/latest/dashboards/)
- [LogQL Query Language](https://grafana.com/docs/loki/latest/query/)
