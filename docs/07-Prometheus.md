# CS2Observability — Prometheus Metrics

This document is the full specification for Prometheus metrics exported by CS2Observability at `GET /metrics`.

For architecture context, see [01-Architecture.md](01-Architecture.md). For collector behaviour, see [05-Collectors.md](05-Collectors.md).

---

## Overview

| Property | Value |
|----------|-------|
| **Endpoint** | `GET /metrics` |
| **Format** | Prometheus text exposition 0.0.4 |
| **Prefix** | `cs2_` |
| **Library** | [prometheus-net](https://github.com/prometheus-net/prometheus-net) 8.x |
| **Sync model** | State snapshot synced on each scrape |

Enable or disable via `MetricsEnabled` in `CS2Observability.json`.

---

## Metric Catalog

### Server

| Metric | Type | Labels | Description |
|--------|------|--------|-------------|
| `cs2_server_up` | Gauge | — | `1` while plugin is loaded and online |
| `cs2_server_uptime_seconds` | Gauge | — | Server uptime from `Server.TickedTime` |
| `cs2_map_info` | Gauge | `map` | `1` for the active map label |
| `cs2_gamemode_info` | Gauge | `mode` | Active mode: plugin/custom when set, else vanilla server mode |
| `cs2_server_mode_info` | Gauge | `mode` | Vanilla CS2 mode (`competitive`, `casual`, …) |
| `cs2_plugin_gamemode_info` | Gauge | `mode` | GameModeManager mode (`retakes`, `surf`, …); `none` when unavailable |
| `cs2_tickrate` | Gauge | — | Server tickrate |
| `cs2_max_players` | Gauge | — | Maximum player slots |

### Players

| Metric | Type | Labels | Description |
|--------|------|--------|-------------|
| `cs2_players` | Gauge | — | Human players (excludes bots and spectators) |
| `cs2_players_ct` | Gauge | — | Connected CT players |
| `cs2_players_t` | Gauge | — | Connected T players |
| `cs2_bots` | Gauge | — | Connected bots |
| `cs2_player_ping` | Gauge | `player`, `steamid` | Per-player ping (ms) |
| `cs2_player_score` | Gauge | `player`, `steamid` | Per-player score |
| `cs2_player_connected_seconds` | Gauge | `player`, `steamid` | Seconds since connect |

### Match

| Metric | Type | Labels | Description |
|--------|------|--------|-------------|
| `cs2_round` | Gauge | — | Current round number |
| `cs2_score_ct` | Gauge | — | CT round wins |
| `cs2_score_t` | Gauge | — | T round wins |
| `cs2_bomb_planted` | Gauge | — | `1` if bomb is planted |
| `cs2_phase_info` | Gauge | `phase` | `1` for active phase (`Warmup`, `Live`, `Freeze`, etc.) |

### Event Counters

| Metric | Type | Labels | Description |
|--------|------|--------|-------------|
| `cs2_player_joins_total` | Counter | — | Player joins since plugin load |
| `cs2_player_disconnects_total` | Counter | — | Player disconnects since plugin load |
| `cs2_map_changes_total` | Counter | `map` | Map changes per map name |
| `cs2_plugin_gamemode_changes_total` | Counter | `mode` | Plugin gamemode changes per mode name |

---

## Example Output

```
# HELP cs2_server_up 1 if the CS2 server plugin is loaded and online.
# TYPE cs2_server_up gauge
cs2_server_up 1
# HELP cs2_players Connected human players (excluding spectators and bots).
# TYPE cs2_players gauge
cs2_players 1
# HELP cs2_map_info Current map (value 1 for active map label).
# TYPE cs2_map_info gauge
cs2_map_info{map="de_dust2"} 1
# HELP cs2_gamemode_info Current gamemode (value 1 for active mode label).
# TYPE cs2_gamemode_info gauge
cs2_gamemode_info{mode="casual"} 1
# HELP cs2_player_ping Per-player ping in milliseconds.
# TYPE cs2_player_ping gauge
cs2_player_ping{player="Ana",steamid="76561198000000000"} 24
```

---

## PromQL Cookbook

### Server overview

```promql
# Server online
cs2_server_up{job="cs2"}

# Current map
cs2_map_info{job="cs2"} == 1

# Current gamemode
cs2_gamemode_info{job="cs2"} == 1

# Player count
cs2_players{job="cs2"}

# Players over time
cs2_players{job="cs2"}
```

### Player table (Grafana table panel)

```promql
cs2_player_ping{job="cs2"}
cs2_player_score{job="cs2"}
cs2_player_connected_seconds{job="cs2"}
```

### Match

```promql
cs2_round{job="cs2"}
cs2_score_ct{job="cs2"}
cs2_score_t{job="cs2"}
cs2_bomb_planted{job="cs2"}
```

### Join rate (per hour)

```promql
rate(cs2_player_joins_total{job="cs2"}[1h]) * 3600
```

### Alert: server down

```promql
cs2_server_up{job="cs2"} == 0
```

### Alert: no players for 30 minutes

```promql
cs2_players{job="cs2"} == 0
```

### Combined with cAdvisor (container CPU)

```promql
rate(container_cpu_usage_seconds_total{name="cs2-modded-server"}[5m]) * 100
```

---

## Prometheus Configuration

Prometheus usually runs **inside Docker** while CS2Observability listens on port **9101** in the CS2 container. From inside the Prometheus container, `localhost` is Prometheus itself — not the game server. On **Linux**, `host.docker.internal` is not defined unless you add it manually (unlike Docker Desktop on Windows/Mac).

Pick one target style:

| Setup | `targets` value |
|-------|-----------------|
| CS2 port `9101` published on host (`9101:9101`) | `172.17.0.1:9101` (default Docker bridge gateway) |
| Prometheus and CS2 on same Docker network | `cs2-modded-server:9101` (container name) |
| `host.docker.internal` on Linux | Add `extra_hosts: ["host.docker.internal:host-gateway"]` to the Prometheus service, then use `host.docker.internal:9101` |

Add to `~/monitoring/prometheus/prometheus.yml`:

```yaml
scrape_configs:
  - job_name: 'cs2'
    scrape_interval: 15s
    static_configs:
      - targets: ['172.17.0.1:9101']
        labels:
          instance: 'cs2-modded-server'
```

To find your host gateway from the Prometheus container:

```bash
docker exec -it <prometheus-container> ip route | awk '/default/ {print $3}'
```

See [examples/prometheus-scrape.yml](../examples/prometheus-scrape.yml).

Reload Prometheus:

```bash
cd ~/monitoring && docker compose kill -s SIGHUP prometheus
```

Verify at `http://mamut.in:9090/targets` — job `cs2` should be **UP**.

---

## Label Cardinality

Per-player gauges use `player` and `steamid` labels. Cardinality is bounded by `maxplayers` (typically ≤ 64). Labels are removed when players disconnect.

Info-style metrics (`cs2_map_info`, `cs2_gamemode_info`, `cs2_phase_info`) use a single active label set to `1`; previous labels are set to `0`.

---

## Deployment Notes

### Plugin dependencies

When deploying, copy these files to the plugin folder:

```
CS2Observability.dll
CS2Observability.deps.json
Prometheus.NetStandard.dll
Microsoft.Extensions.ObjectPool.dll
Microsoft.Extensions.Http.dll
```

CounterStrikeSharp loads dependencies from the plugin directory (not `deps.json`). Copy all five files above; missing assemblies cause `FileNotFoundException` at plugin load.

### Docker port

Expose port `9101` in your CS2 container `docker-compose.yml`:

```yaml
ports:
  - "9101:9101/tcp"
```

---

## Implementation

| Class | Role |
|-------|------|
| `MetricRegistry` | Defines and updates all `cs2_*` metrics |
| `PrometheusExporter` | Syncs state snapshot and exports text format |
| `EventPublisher` | Increments event counters on join/leave/map change |

Metrics are synced from `StateManager.GetSnapshot()` on each `/metrics` scrape.

---

## Further Reading

- [05-Collectors.md](05-Collectors.md) — Event collection
- [Prometheus naming conventions](https://prometheus.io/docs/practices/naming/)
- [prometheus-net documentation](https://github.com/prometheus-net/prometheus-net)
- [Documentation Index](README.md)
