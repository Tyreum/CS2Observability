# CS2Observability — Vision

> **Prometheus & Grafana observability plugin for CounterStrikeSharp.**

This document defines the product vision, goals, and guiding principles for CS2Observability. For technical design details, see [01-Architecture.md](01-Architecture.md).

---

## Executive Summary

CS2Observability aims to become the **node_exporter for Counter-Strike 2 servers** — a standard, open-source CounterStrikeSharp plugin that exposes everything meaningful about a CS2 server's runtime state in Prometheus format, with companion JSON APIs and structured logs for Grafana dashboards.

If you operate a CS2 server and already run Prometheus and Grafana for infrastructure monitoring, this plugin fills the gap between *container metrics* (CPU, RAM, network) and *game state* (map, gamemode, players, scores, rounds).

---

## Problem Domain

### Infrastructure observability is solved

Modern CS2 server deployments often run inside Docker on Linux hosts with a standard observability stack:

- **Prometheus** scrapes host metrics via node-exporter and container metrics via cAdvisor
- **Loki + Promtail** collect container logs via Docker service discovery
- **Grafana** visualizes both metrics and logs

This stack answers questions like *"Is the CS2 container using too much CPU?"* or *"When did the container last restart?"* — but it cannot answer *"What gamemode is active?"*, *"How many players are connected?"*, or *"Who joined in the last hour?"*

### Game-state observability is unsolved

The information server operators care about most — current map, gamemode, player count, player names, scores, round number, bomb status — is **game state**, not infrastructure state. These values are not exposed by cAdvisor, node-exporter, or vanilla Docker logs.

### Why log parsing is insufficient

A natural first attempt is to parse the CS2 container's stdout logs in Loki. In practice, this fails for several reasons:

1. **Startup noise dominates.** On a typical modded server (GameModeManager, CustomVotes, InventorySimulator, etc.), container logs are overwhelmingly plugin initialization output — vote registration, config loading, addon management — not runtime player events.

2. **No structured events.** Even when player activity appears in console output, it is unstructured text with inconsistent formatting across plugins and game events.

3. **No real-time metrics.** Log parsing can reconstruct historical events with delay, but it cannot produce the gauge and counter time series that Grafana dashboards need for live stat panels and alerts.

4. **Fragile queries.** LogQL patterns like `|= "connected"` or `|= "joined"` break when log formats change, plugins update, or localization differs.

**Conclusion:** Game state must be collected at the source — inside the CS2 server process — and exported in observability-native formats.

---

## Project Goals

### Primary goal

Expose all meaningful CS2 server state as **Prometheus metrics** following naming conventions and best practices, scrapeable on a configurable interval (default: 15 seconds).

### Secondary goals

- Provide a **JSON HTTP API** (`/status`, `/players`, `/events`) for tooling, scripts, and optional Grafana Infinity datasource integration
- Emit **structured JSON log events** (player join/leave, map change, mode change) to stdout for ingestion by Loki via Promtail
- Ship **Grafana dashboard JSON** that works out of the box with the exported metrics and log format

### Non-goals for v1.0

The following are explicitly deferred to keep the initial release focused:

- Web administration panel
- Steam Web API enrichment (avatars, profile names, countries)
- Match history persistence (database or file storage)
- WebSocket live push updates
- OpenTelemetry trace export
- Discord or Telegram notification integrations
- Plugin-to-plugin metric extension API

These may appear in future releases as stretch goals.

---

## Target Users

| User | Need |
|------|------|
| **Self-hosted server operators** | Monitor their own CS2 server alongside existing Prometheus/Grafana infrastructure (reference deployment: `cs2-modded-server` on mamut.in) |
| **Community server networks** | Standardized dashboards and alerts across multiple game servers |
| **CounterStrikeSharp plugin developers** | A reference implementation for exposing game state as metrics |
| **SRE / DevOps engineers** | Combine game-state panels with container resource panels on unified Grafana dashboards |

---

## Design Principles

### 1. Observability-first

Every meaningful game event should be observable — either as a Prometheus metric, a structured log line, or both. If it happens on the server and an admin would care about it, CS2Observability should capture it.

### 2. Separation of concerns

The plugin is organized into independent layers:

```
Event Collectors → State Manager → Metrics Exporter / HTTP API / Structured Logger
```

Collectors listen to CounterStrikeSharp events. State holds current snapshots. Exporters read state without knowing how it was collected. This makes each layer testable and replaceable.

### 3. Low overhead

The plugin runs inside the game server process on the main thread. Event handlers must not block on I/O. HTTP endpoints serve pre-computed snapshots. Target: less than 1 millisecond of overhead per server tick (to be validated during implementation).

### 4. Prometheus-native

All metrics use the `cs2_` prefix and follow [Prometheus naming conventions](https://prometheus.io/docs/practices/naming/). Label cardinality is controlled — per-player gauges are acceptable for connected players (bounded by `maxplayers`); unbounded per-player counter time series are avoided.

### 5. Grafana-ready

Dashboards ship with the repository under `dashboards/`. Panel queries, variables, and thresholds are pre-configured. Users import JSON and connect their existing Prometheus and Loki datasources.

### 6. Extensible

The architecture reserves hooks for future third-party plugins to contribute additional metrics or events. The v1.0 release focuses on core game state; extension APIs come later.

### 7. Production-ready

Configuration is validated on load. The HTTP server shuts down gracefully on plugin unload. Structured logging uses a consistent JSON schema. Documentation and implementation stay synchronized across milestones.

---

## Comparison to Alternatives

| Approach | Pros | Cons |
|----------|------|------|
| **RCON polling (external exporter)** | No plugin install required | High latency, authentication complexity, incomplete state, fragile parsing of text responses |
| **Log parsing (Loki/LogQL only)** | No code on the game server | Unstructured, no real-time gauges, fragile queries, dominated by startup noise |
| **Query API scraping (e.g. CS2Stats)** | Rich data if API exists | Depends on third-party service, not self-hosted, may not cover modded servers |
| **CSS in-process plugin (chosen)** | Full game API access, low latency, self-contained | Must run inside CS2 process; requires CounterStrikeSharp |

CS2Observability chooses the in-process plugin approach because it provides the most complete, lowest-latency, and most reliable access to game state — the same reason node_exporter runs on the host rather than polling `/proc` remotely.

---

## Success Criteria for v1.0

The following measurable outcomes define a successful first release:

| Criterion | Target |
|-----------|--------|
| Prometheus scrape | `/metrics` endpoint scraped every 15s without errors |
| Live dashboard | Grafana shows current map, gamemode, player count, and live player table |
| Event timeline | Player join/leave events visible in Loki within 5 seconds |
| Performance | Plugin overhead under 1ms per tick (measured on reference server) |
| Portability | Any CounterStrikeSharp CS2 server can install the plugin and get working metrics |
| Documentation | Full docs for configuration, metrics, API, and dashboards |

---

## Roadmap Overview

Development proceeds in documentation-driven phases. Each phase produces docs first, then implementation.

| Phase | Focus | Key Deliverables |
|-------|-------|-----------------|
| **0 — Foundation** | Vision and architecture | README, Vision, Architecture (this document set) |
| **1 — Core** | Plugin skeleton and state | Plugin loading, ServerState, PlayerState, configuration |
| **2 — Data Collection** | Event collectors | Player, match, map, round, bomb collectors |
| **3 — APIs** | HTTP endpoints | `/health`, `/status`, `/players`, `/events`, `/metrics`, `/version` |
| **4 — Metrics** | Prometheus export | Full `cs2_*` metric catalog |
| **5 — Dashboards** | Grafana | Server Overview, Player Overview, Match Overview, Performance |
| **6 — Release** | Packaging and CI | Docker examples, GitHub Actions, NuGet package |

Detailed milestone breakdown will be documented in [02-Roadmap.md](02-Roadmap.md) (planned).

---

## Stretch Goals

Once the core exporter is stable, future releases may add:

- **Steam player enrichment** — avatars, profile names, country flags via Steam Web API
- **Heatmaps** — player activity and death location visualization
- **Match history persistence** — store completed match summaries for long-term analytics
- **WebSocket live updates** — push state changes to external consumers in real time
- **OpenTelemetry traces** — distributed tracing for server operations
- **Discord integration** — alert notifications and status embeds
- **Web administration panel** — browser-based server overview without Grafana
- **Grafana annotation support** — automatic annotations for map changes, restarts, and mode switches
- **Plugin-to-plugin extensions** — allow other CSS plugins to register custom metrics

These are explicitly out of scope for v1.0 and will be prioritized based on community feedback after the initial release.

---

## Positioning

CS2Observability is designed to sit alongside established observability tools, not replace them:

| Tool | Scope | Relationship to CS2Observability |
|------|-------|-------------------------------|
| node_exporter | Linux host metrics | Complementary — CS2Observability does not replace host monitoring |
| cAdvisor | Docker container metrics | Complementary — combine cAdvisor CPU/RAM panels with CS2 game panels |
| Loki + Promtail | Container log aggregation | Complementary — CS2Observability adds structured game events to the same pipeline |
| Blackbox Exporter | HTTP/TCP endpoint probing | Complementary — probe external reachability; CS2Observability reports internal game state |

Together, these tools provide a complete picture: *infrastructure health*, *container resources*, and *game state* — all in one Grafana instance.

---

## Further Reading

- [01-Architecture.md](01-Architecture.md) — System design, ADRs, and integration topology
- [README.md](../README.md) — Project overview and quick start
- [Documentation Index](README.md) — Full documentation catalog
