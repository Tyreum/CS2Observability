# CS2Observability — Grafana Dashboards

This document describes the bundled Grafana dashboard, import steps, variables, and panel queries.

For metrics reference, see [07-Prometheus.md](07-Prometheus.md). For architecture context, see [01-Architecture.md](01-Architecture.md).

---

## Overview

| Property | Value |
|----------|-------|
| **Dashboard file** | [dashboards/cs2-observability.json](../dashboards/cs2-observability.json) |
| **UID** | `cs2-observability` |
| **Refresh** | 15s (matches Prometheus scrape interval) |
| **Data sources** | Prometheus (metrics), Loki (structured logs) |

The dashboard is organized in five rows matching the Phase 5 milestone deliverables:

| Row | Content |
|-----|---------|
| **Server Overview** | Online status, map, gamemode, players, bots, uptime, player count chart |
| **Players** | Live player table (ping, score, connected time), join/disconnect rate |
| **Match** | Round, CT/T scores, bomb status, phase, match progress chart |
| **Performance** | cAdvisor container CPU and memory for the CS2 container |
| **Events (Loki)** | Structured `CS2Observability` log stream |

---

## Prerequisites

1. CS2Observability plugin running with `MetricsEnabled: true`
2. Prometheus scraping job `cs2` **UP** (see [07-Prometheus.md](07-Prometheus.md))
3. Grafana with **Prometheus** and **Loki** datasources configured
4. cAdvisor metrics in Prometheus (for Performance row)
5. Promtail shipping CS2 container logs to Loki with `service_name` label (for Events row)

---

## Import

### Grafana UI

1. Open Grafana → **Dashboards** → **New** → **Import**
2. Upload `dashboards/cs2-observability.json` or paste its contents
3. Select your **Prometheus** datasource when prompted
4. Select your **Loki** datasource when prompted
5. Click **Import**

### Grafana provisioning (optional)

Mount the dashboard in your Grafana container:

```yaml
# docker-compose.yml (grafana service)
volumes:
  - ./provisioning/dashboards:/etc/grafana/provisioning/dashboards
  - ../CS2Observability/dashboards:/var/lib/grafana/dashboards/cs2
```

`provisioning/dashboards/cs2.yml`:

```yaml
apiVersion: 1
providers:
  - name: CS2
    folder: CS2
    type: file
    options:
      path: /var/lib/grafana/dashboards/cs2
```

---

## Dashboard Variables

Pre-configured variables — adjust defaults if your labels differ:

| Variable | Type | Default | Purpose |
|----------|------|---------|---------|
| `datasource` | Datasource | (pick Prometheus) | Prometheus metrics |
| `loki_datasource` | Datasource | (pick Loki) | Structured event logs |
| `job` | Query | `cs2` | Prometheus scrape job |
| `instance` | Query | `cs2-modded-server` | Scrape target instance |
| `container` | Query | `cs2-modded-server` | cAdvisor `name` label |
| `service_name` | Text | `cs2-modded-server` | Loki label for CS2 container logs |

No manual query editing is required after import if your scrape job uses `job="cs2"` and `instance="cs2-modded-server"` as in [examples/prometheus-scrape.yml](../examples/prometheus-scrape.yml).

---

## Panel Query Reference

### Server Overview

```promql
cs2_server_up{job="$job", instance=~"$instance"}
cs2_map_info{job="$job", instance=~"$instance"} == 1
cs2_server_mode_info{job="$job", instance=~"$instance"} == 1
cs2_plugin_gamemode_info{job="$job", instance=~"$instance", mode!="none"} == 1
cs2_gamemode_info{job="$job", instance=~"$instance"} == 1
cs2_players{job="$job", instance=~"$instance"}
cs2_bots{job="$job", instance=~"$instance"}
cs2_server_uptime_seconds{job="$job", instance=~"$instance"}
```

### Players

```promql
cs2_player_ping{job="$job", instance=~"$instance"}
cs2_player_score{job="$job", instance=~"$instance"}
cs2_player_connected_seconds{job="$job", instance=~"$instance"}
rate(cs2_player_joins_total{job="$job", instance=~"$instance"}[1h]) * 3600
```

### Match

```promql
cs2_round{job="$job", instance=~"$instance"}
cs2_score_ct{job="$job", instance=~"$instance"}
cs2_score_t{job="$job", instance=~"$instance"}
cs2_bomb_planted{job="$job", instance=~"$instance"}
cs2_phase_info{job="$job", instance=~"$instance"} == 1
```

### Performance (cAdvisor)

```promql
rate(container_cpu_usage_seconds_total{name="$container"}[5m]) * 100
container_memory_working_set_bytes{name="$container"}
```

### Events (Loki)

```logql
{service_name="$service_name"} | json | source="CS2Observability"
```

Filtered views:

```logql
{service_name="$service_name"} | json | event="player_join"
{service_name="$service_name"} | json | event="map_change"
```

---

## Alerting

Example Prometheus alert rules are in [examples/prometheus-alerts.yml](../examples/prometheus-alerts.yml):

| Alert | Condition |
|-------|-----------|
| `CS2ServerDown` | `cs2_server_up == 0` for 2m |
| `CS2ScrapeFailed` | `up{job="cs2"} == 0` for 2m |
| `CS2NoPlayers` | Server up but no players for 30m |
| `CS2HighContainerCpu` | Container CPU > 90% for 10m |
| `CS2HighContainerMemory` | Working set > 3 GB for 10m |

Mount the rules file in Prometheus and configure Alertmanager or Grafana alerting as needed.

---

## Privacy Note

Per-player panels expose **SteamID64** in metric labels. Restrict dashboard access if IDs should not be visible to all Grafana users.

---

## Troubleshooting

| Symptom | Check |
|---------|-------|
| All panels empty | Prometheus datasource selected; `job` variable matches scrape config |
| Server row works, Performance empty | cAdvisor running; `container` variable matches `name` label |
| Events row empty | Loki datasource; Promtail `service_name` label; `StructuredLoggingEnabled: true` |
| Map/Gamemode/Phase stat empty | Re-import dashboard v2+; panels need `instant: true` and `textMode: name` for `*_info` metrics |
| Player table missing columns | At least one player connected; per-player metrics need active series |

---

## Further Reading

- [07-Prometheus.md](07-Prometheus.md) — Full metric catalog and PromQL cookbook
- [05-Collectors.md](05-Collectors.md) — Event types that appear in Loki
- [02-Roadmap.md](02-Roadmap.md) — Phase 5 acceptance criteria
