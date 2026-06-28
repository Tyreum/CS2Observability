# CS2Observability — Development Roadmap

This document defines the development phases, milestones, and acceptance criteria for CS2Observability. Documentation and implementation proceed in lockstep — each milestone ships docs before or alongside code.

For product vision, see [00-Vision.md](00-Vision.md). For technical design, see [01-Architecture.md](01-Architecture.md).

---

## Development Phases

| Phase | Focus | Documentation | Implementation |
|-------|-------|---------------|----------------|
| **0 — Foundation** | Vision and architecture | README, Vision, Architecture | — |
| **1 — Core** | Plugin skeleton and state | Roadmap, Project Structure, Server State | Plugin load, configuration, state models, event registration |
| **2 — Data Collection** | Event collectors | Collectors, Events reference | Player, match, map, round, bomb collectors |
| **3 — APIs** | HTTP endpoints | HTTP API spec | `/health`, `/status`, `/players`, `/events`, `/version` |
| **4 — Metrics** | Prometheus export | Prometheus spec | Full `cs2_*` metric catalog |
| **5 — Dashboards** | Grafana | Grafana spec | Dashboard JSON files |
| **6 — Release** | Packaging and CI | Configuration, Testing, CI, Releases | NuGet, GitHub Actions, Docker examples |

---

## Milestones

### Milestone 1 — Project Skeleton

**Status:** Complete (Phase 1)

| Deliverable | Description |
|-------------|-------------|
| Solution layout | `.sln`, `.csproj`, folder structure per [03-Project-Structure.md](03-Project-Structure.md) |
| Plugin entry point | `Plugin.cs` extends `BasePlugin`, loads and unloads cleanly |
| Configuration | `Configuration.cs` + `CS2Observability.json` with validation |
| HTTP server stub | `HttpServer` starts on port 9101, serves `GET /health` |
| Example config | `examples/CS2Observability.json` |

**Acceptance criteria:**

- [x] `dotnet build` succeeds
- [x] Plugin logs startup message on CS2 server load
- [x] `GET /health` returns JSON `{"status":"ok"}` when plugin is running
- [x] Configuration defaults applied when JSON file is missing

---

### Milestone 2 — Server State

**Status:** Complete (Phase 1)

| Deliverable | Description |
|-------------|-------------|
| `ServerState` | Map, gamemode, max players, uptime, online flag |
| `PlayerState` | Per-player name, SteamID, team, ping, score, connection time |
| `MatchState` | Round, CT/T scores, phase (stub) |
| `StateManager` | Thread-safe state store with snapshot reads |
| `ServerStateRefresher` | Periodic timer refresh from CounterStrikeSharp APIs |
| `MapCollector` | Map change detection via `EventGameNewmap` |

**Acceptance criteria:**

- [x] State reflects current map from `Server.MapName`
- [x] Player list populated from `Utilities.GetPlayers()`
- [x] Snapshots are immutable copies safe for HTTP/metrics reads
- [x] State documented in [04-Server-State.md](04-Server-State.md)

---

### Milestone 3 — Player Collectors

**Status:** Complete (Phase 2)

| Deliverable | Description |
|-------------|-------------|
| `PlayerCollector` | Join, leave, team change, rename handlers |
| Event logging | Structured JSON `player_join` / `player_disconnect` to stdout |
| Gauge cleanup | Remove stale per-player state on disconnect |

**Acceptance criteria:**

- [x] Join events update player count within one tick
- [x] Disconnect removes player from state and cleans up labels
- [x] Structured log lines parseable by Loki `| json`

---

### Milestone 4 — Round and Match Collectors

**Status:** Complete (Phase 2)

| Deliverable | Description |
|-------------|-------------|
| `RoundCollector` | Round start/end, freeze end, warmup detection |
| `MatchCollector` | Bomb planted/defused, phase transitions |
| Score tracking | CT/T scores from game rules |

**Acceptance criteria:**

- [x] Round number updates on `EventRoundStart`
- [x] Bomb planted flag toggles correctly
- [x] Match phase reflected in `MatchState.Phase`

---

### Milestone 5 — Prometheus Exporter

**Status:** Complete (Phase 4)

| Deliverable | Description |
|-------------|-------------|
| `MetricRegistry` | All `cs2_*` gauges, counters, info metrics |
| `PrometheusExporter` | prometheus-net integration on `/metrics` |
| Label management | Per-player gauge lifecycle |

**Acceptance criteria:**

- [x] Prometheus scrapes `/metrics` without errors
- [x] All metrics in [07-Prometheus.md](07-Prometheus.md) are exported
- [x] Metric names follow `cs2_` prefix convention

---

### Milestone 6 — JSON API

**Status:** Complete (Phase 3 / Phase 6 docs)

| Deliverable | Description |
|-------------|-------------|
| `/status` | Full server snapshot |
| `/players` | Connected players array |
| `/events` | Recent events ring buffer |
| `/version` | Plugin and API version |

**Acceptance criteria:**

- [x] All endpoints return valid JSON
- [x] Endpoints operational on reference deployment
- [x] Documented in [06-HTTP-API.md](06-HTTP-API.md)

---

### Milestone 7 — Grafana Dashboards

**Status:** Complete (Phase 5)

| Deliverable | Description |
|-------------|-------------|
| Server Overview | Map, gamemode, player count, round |
| Player Overview | Live table, connection timeline |
| Match Overview | Scores, bomb status, phase |
| Performance | Game metrics + cAdvisor container panels |

**Acceptance criteria:**

- [x] Dashboards import without manual query editing
- [x] Variables for Prometheus job and Loki service name pre-configured
- [x] Documented in [08-Grafana.md](08-Grafana.md)

---

### Milestone 8 — Alerting

**Status:** Complete (Phase 5)

| Deliverable | Description |
|-------------|-------------|
| Server down alert | `cs2_server_up == 0` or scrape failure |
| Empty server alert | No players for extended period |
| Resource alerts | High CPU/memory on CS2 container (cAdvisor) |
| Error log alert | Spike in error-level structured logs |

**Acceptance criteria:**

- [x] Alert rules documented with PromQL/LogQL examples
- [ ] Tested against reference deployment on mamut.in

---

### Milestone 9 — Docker and Examples

**Status:** Complete (Phase 6)

| Deliverable | Description |
|-------------|-------------|
| `examples/prometheus-scrape.yml` | Sample scrape job for `cs2` |
| `docker/` | Notes for port mapping in CS2 containers |
| Integration guide | Connecting to existing `~/monitoring/` stack |

---

### Milestone 10 — Release

**Status:** Complete (Phase 6)

| Deliverable | Description |
|-------------|-------------|
| GitHub Actions CI | Build, test on push/PR |
| Release packaging | `scripts/package-release.ps1` |
| GitHub Release | Tagged releases with changelog |
| `CONTRIBUTING.md` | Contributor guide |

**Acceptance criteria:**

- [x] v1.0.0 ready to tag
- [x] Installation documented in README
- [x] CI workflow in `.github/workflows/ci.yml`

---

## Version Strategy

| Version | Scope |
|---------|-------|
| `0.1.x` | Phase 1 — Core skeleton, state, basic collectors |
| `0.2.x` | Phase 2 — Full event collectors, structured logs, `/events` |
| `0.3.x` | Phase 3 — HTTP API |
| `0.4.x` | Phase 4 — Prometheus metrics |
| `0.5.x` | Phase 5 — Grafana dashboards and alerts |
| `1.0.0` | Phase 6 — Production release |

---

## Current Status

**Active phase:** 6 — Release (**complete**)

**v1.0.0** — production release. See [12-Releases.md](12-Releases.md) and [CHANGELOG.md](../CHANGELOG.md).

---

## Further Reading

- [03-Project-Structure.md](03-Project-Structure.md) — Repository layout
- [04-Server-State.md](04-Server-State.md) — State model specification
- [01-Architecture.md](01-Architecture.md) — System design and ADRs
- [Documentation Index](README.md)
