# CS2Observability — Project Structure

This document defines the repository layout, module boundaries, naming conventions, and dependency rules for CS2Observability.

For the development roadmap, see [02-Roadmap.md](02-Roadmap.md). For state model details, see [04-Server-State.md](04-Server-State.md).

---

## Repository Layout

```
CS2Observability/
├── README.md
├── LICENSE
├── CHANGELOG.md                          # planned
├── CONTRIBUTING.md                       # planned
├── CHANGELOG.md                          # Release history
├── CONTRIBUTING.md                       # Contributor guide
├── CS2Observability.sln
├── .gitignore
│
├── docs/                                 # Documentation (documentation-driven development)
│   ├── README.md
│   ├── 00-Vision.md
│   ├── 01-Architecture.md
│   ├── 02-Roadmap.md
│   ├── 03-Project-Structure.md           # this document
│   ├── 04-Server-State.md
│   └── ...
│
├── src/
│   └── CS2Observability/
│       ├── CS2Observability.csproj
│       ├── Core/                         # Plugin lifecycle and configuration
│       ├── State/                        # In-memory state models and store
│       ├── Events/                       # CounterStrikeSharp event collectors
│       ├── Metrics/                      # Prometheus registry (Phase 4)
│       ├── Http/                         # HTTP server and endpoints
│       ├── Models/                       # Shared DTOs and enums
│       └── Utils/                        # Helpers (Phase 2+)
│
├── tests/
│   └── CS2Observability.Tests/
├── dashboards/
├── docker/                               # Docker / monitoring integration
└── examples/
    └── CS2Observability.json             # Sample plugin configuration
```

---

## Source Module Boundaries

### Core (`src/CS2Observability/Core/`)

**Responsibility:** Plugin entry point, configuration loading, component wiring, lifecycle.

| File | Purpose |
|------|---------|
| `Plugin.cs` | Extends `BasePlugin`; orchestrates load/unload |
| `Configuration.cs` | Strongly typed config with defaults and validation |

**Dependencies:** State, Events, Http. Must not reference Metrics directly until Phase 4.

**Rules:**

- `Load()` wires dependencies in order: config → state → collectors → HTTP server
- `Unload()` stops HTTP server and timers in reverse order
- All CounterStrikeSharp event handlers delegate to collectors — no business logic in `Plugin.cs`

---

### State (`src/CS2Observability/State/`)

**Responsibility:** Thread-safe in-memory representation of server, player, and match state.

| File | Purpose |
|------|---------|
| `ServerState.cs` | Server-level snapshot (map, gamemode, uptime) |
| `PlayerState.cs` | Single connected player record |
| `MatchState.cs` | Match-level snapshot (round, scores, phase) |
| `StateManager.cs` | Central store; provides immutable snapshots |

**Dependencies:** Models only. No CounterStrikeSharp references in state types (keeps them testable).

**Rules:**

- All mutations go through `StateManager`
- Reads for HTTP/metrics use `GetSnapshot()` returning immutable copies
- One `lock` per `StateManager` — keep critical sections short

---

### Events (`src/CS2Observability/Events/`)

**Responsibility:** CounterStrikeSharp game event handlers and periodic refresh.

| File | Purpose |
|------|---------|
| `PlayerCollector.cs` | Player connect/disconnect/team change |
| `MapCollector.cs` | Map change events |
| `ServerStateRefresher.cs` | Periodic refresh from `Server.*` and `Utilities.GetPlayers()` |
| `MatchCollector.cs` | Round/match events (Phase 2) |
| `RoundCollector.cs` | Round lifecycle (Phase 2) |

**Dependencies:** State, Models, CounterStrikeSharp.API.

**Rules:**

- Copy event properties before any deferred work (CSS constraint)
- No blocking I/O in event handlers
- Each collector owns writes to its slice of state

---

### Http (`src/CS2Observability/Http/`)

**Responsibility:** HTTP listener, routing, JSON responses.

| File | Purpose |
|------|---------|
| `HttpServer.cs` | `HttpListener` lifecycle, request routing |
| `HealthEndpoint.cs` | `GET /health` (Phase 1) |
| `StatusEndpoint.cs` | `GET /status` (Phase 3) |
| `PlayersEndpoint.cs` | `GET /players` (Phase 3) |
| `MetricsEndpoint.cs` | `GET /metrics` (Phase 4) |

**Dependencies:** State, Configuration.

**Rules:**

- Serve pre-computed snapshots only — no CSS API calls in HTTP handlers
- Run listener on thread pool; never block game thread
- Return `404` for unimplemented endpoints until their phase ships

---

### Metrics (`src/CS2Observability/Metrics/`) — Phase 4

**Responsibility:** prometheus-net metric registration and exposition.

| File | Purpose |
|------|---------|
| `MetricRegistry.cs` | Defines all `cs2_*` metrics |
| `PrometheusExporter.cs` | Syncs state snapshots to metric values |

**Dependencies:** State, prometheus-net.

---

### Models (`src/CS2Observability/Models/`)

**Responsibility:** Shared enums, constants, and DTOs used across layers.

| File | Purpose |
|------|---------|
| `CsTeam.cs` | Team enumeration (CT, T, Spectator, Unknown) |
| `MatchPhase.cs` | Match phase enumeration |
| `PluginConstants.cs` | Default port, metric prefix, version constants |

---

## Naming Conventions

### C# Code

| Element | Convention | Example |
|---------|------------|---------|
| Namespace | `CS2Observability.{Layer}` | `CS2Observability.State` |
| Classes | PascalCase | `StateManager` |
| Interfaces | `I` prefix | `IStateReader` (if needed) |
| Private fields | `_camelCase` | `_stateManager` |
| Config properties | PascalCase | `HttpPort` |
| JSON config keys | PascalCase | `"HttpPort": 9101` |

### Prometheus Metrics (Phase 4)

| Element | Convention | Example |
|---------|------------|---------|
| Prefix | `cs2_` | `cs2_players` |
| Labels | snake_case | `player`, `steamid`, `map` |
| Counters | `_total` suffix | `cs2_player_joins_total` |
| Info-style | `_info` suffix | `cs2_map_info` |

### Structured Logs

| Field | Type | Example |
|-------|------|---------|
| `level` | string | `"info"` |
| `event` | string | `"player_join"` |
| `ts` | ISO 8601 | `"2026-06-27T10:15:00Z"` |
| `player` | string | `"Ana"` |
| `steamid` | string | `"76561198000000000"` |

---

## Dependency Rules

```mermaid
flowchart BT
    Models[Models]
    State[State]
    Events[Events]
    Http[Http]
    Metrics[Metrics]
    Core[Core]

    State --> Models
    Events --> State
    Events --> Models
    Http --> State
    Metrics --> State
    Core --> State
    Core --> Events
    Core --> Http
    Core --> Metrics
```

**Allowed:**

- Events → State, Models, CounterStrikeSharp.API
- Http → State, Models
- Core → everything

**Forbidden:**

- State → Events, Http, Metrics, CounterStrikeSharp.API
- Models → anything except BCL
- Http → CounterStrikeSharp.API (HTTP must not touch game APIs)

---

## Build Configuration

### Project File

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <RootNamespace>CS2Observability</RootNamespace>
    <AssemblyName>CS2Observability</AssemblyName>
  </PropertyGroup>
</Project>
```

### NuGet Dependencies

| Package | Phase | Purpose |
|---------|-------|---------|
| `CounterStrikeSharp.API` | 1 | Plugin host API |
| `prometheus-net` | 4 | Prometheus metrics |
| `Microsoft.Extensions.Configuration.Json` | 1 | Optional — config parsing |

CounterStrikeSharp.API version is pinned in `.csproj` for reproducible builds. Upgrade deliberately when the reference CS2 server upgrades CounterStrikeSharp.

### Output

Build produces `CS2Observability.dll` deployed to:

```
csgo/addons/counterstrikesharp/plugins/CS2Observability/
├── CS2Observability.dll
├── CS2Observability.deps.json
├── CS2Observability.pdb
└── CS2Observability.json
```

---

## Plugin Configuration File

Location: same directory as the plugin DLL.

File name: `CS2Observability.json`

See [examples/CS2Observability.json](../examples/CS2Observability.json) for the sample configuration and [04-Server-State.md](04-Server-State.md) for how config affects refresh behavior.

---

## Testing Strategy (Preview)

| Layer | Test Approach |
|-------|---------------|
| State | Unit tests without CSS dependency |
| Events | Integration tests on CS2 server (manual/automated) |
| Http | Unit tests with mock state snapshots |
| Metrics | Snapshot tests of `/metrics` output |

Full testing documentation: [10-Testing.md](10-Testing.md) *(planned)*.

---

## Further Reading

- [02-Roadmap.md](02-Roadmap.md) — Milestones and phases
- [04-Server-State.md](04-Server-State.md) — State model specification
- [01-Architecture.md](01-Architecture.md) — System design
- [Documentation Index](README.md)
