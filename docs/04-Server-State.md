# CS2Observability — Server State

This document specifies the in-memory state models used by CS2Observability: what each field represents, how it is populated, and how snapshots are consumed by HTTP and metrics layers.

For repository layout, see [03-Project-Structure.md](03-Project-Structure.md). For architecture context, see [01-Architecture.md](01-Architecture.md).

---

## Overview

CS2Observability maintains three state domains:

| Domain | Type | Updated By | Consumed By |
|--------|------|------------|-------------|
| Server | `ServerState` | `ServerStateRefresher`, `MapCollector` | `/status`, `/metrics` |
| Players | `IReadOnlyList<PlayerState>` | `PlayerCollector`, `ServerStateRefresher` | `/players`, `/status`, `/metrics` |
| Match | `MatchState` | `ServerStateRefresher`, match collectors (Phase 2) | `/status`, `/metrics` |

All state lives in `StateManager`, which provides thread-safe mutations and immutable snapshot reads.

---

## StateManager

Central store coordinating all state domains.

### Responsibilities

- Accept updates from collectors (write path)
- Provide `GetSnapshot()` returning an immutable `ObservabilitySnapshot` (read path)
- Track plugin load time for uptime calculation

### Thread Safety

- Single `lock` object guards all state mutations and snapshot creation
- Snapshot copies are taken inside the lock and returned as immutable records
- HTTP handlers and future metric scrapes never hold the lock

### Snapshot Type

```csharp
public sealed record ObservabilitySnapshot(
    ServerState Server,
    IReadOnlyList<PlayerState> Players,
    MatchState Match,
    DateTimeOffset CapturedAt);
```

---

## ServerState

Represents server-level runtime information.

### Fields

| Field | Type | Source | Description |
|-------|------|--------|-------------|
| `Online` | `bool` | Plugin lifecycle | `true` while plugin is loaded |
| `Hostname` | `string` | ConVar `hostname` | Server display name |
| `Map` | `string` | `Server.MapName` | Current map (e.g. `de_mirage`) |
| `ServerMode` | `string` | `game_type` / `game_mode` convars | Vanilla mode (e.g. `competitive`) |
| `PluginGamemode` | `string` | GameModeManager API | Custom mode (e.g. `retakes`); empty when unavailable |
| `Gamemode` | `string` | Computed | `PluginGamemode` if set, else `ServerMode` |
| `MaxPlayers` | `int` | `Server.MaxPlayers` | Server slot limit |
| `PlayerCount` | `int` | Derived | Non-spectator connected players |
| `BotCount` | `int` | Derived | Connected bots |
| `UptimeSeconds` | `double` | `Server.TickedTime` | Server uptime in seconds |
| `Tickrate` | `int` | ConVar `sv` tickrate | Server tickrate (default 64 or 128) |

### Update Frequency

| Field | Trigger |
|-------|---------|
| `Map` | `EventGameNewmap` + periodic refresh |
| `Gamemode` | Periodic refresh (Phase 2: mode change events) |
| `PlayerCount`, `BotCount` | Player collector + periodic refresh |
| `UptimeSeconds` | Every refresh interval |

### Gamemode detection

| Field / metric | Source | Example |
|----------------|--------|---------|
| `serverMode` / `cs2_server_mode_info` | `game_type` + `game_mode` convars | `competitive` |
| `pluginGamemode` / `cs2_plugin_gamemode_info` | [GameModeManager](https://github.com/nickj609/GameModeManager) Shared API | `retakes` |
| `gamemode` / `cs2_gamemode_info` | Plugin mode when set, else server mode | `retakes` |

Enable with `"UseGameModeManager": true` in `CS2Observability.json` (default). Requires GameModeManager on the server (included in [cs2-modded-server](https://github.com/kus/cs2-modded-server)).

Mode changes via `!modes` publish a `gamemode_change` structured log event and increment `cs2_plugin_gamemode_changes_total`.

---

## PlayerState

Represents a single connected player.

### Fields

| Field | Type | Source | Description |
|-------|------|--------|-------------|
| `SteamId` | `ulong` | `CCSPlayerController.SteamID` | SteamID64 |
| `Name` | `string` | `CCSPlayerController.PlayerName` | Display name |
| `Team` | `CsTeam` | `CCSPlayerController.Team` | CT, T, Spectator, or Unknown |
| `Ping` | `int` | `CCSPlayerController.Ping` | Network ping in ms |
| `Score` | `int` | `CCSPlayerController.Score` | Current score |
| `ConnectedAt` | `DateTimeOffset` | Plugin clock on connect | When player joined |
| `ConnectedSeconds` | `double` | Derived | Seconds since connect |
| `IsBot` | `bool` | `CCSPlayerController.IsBot` | Whether player is a bot |

### Identity Key

Players are keyed by **SteamID** in the state dictionary. Bots use their entity/userid as fallback when SteamID is 0.

### Lifecycle

```mermaid
stateDiagram-v2
    [*] --> Connected: EventPlayerConnectFull
    Connected --> Connected: Refresh ping/score
    Connected --> Disconnected: EventPlayerDisconnect
    Disconnected --> [*]: Removed from state
```

On disconnect:

1. Player entry removed from `StateManager`
2. Per-player metric labels cleaned up (Phase 4)
3. Structured `player_disconnect` log emitted (Phase 2)

### JSON Serialization (for `/players`)

```json
{
  "steamid": "76561198000000000",
  "name": "Ana",
  "team": "CT",
  "score": 18,
  "ping": 21,
  "connectedFor": 542,
  "isBot": false
}
```

---

## MatchState

Represents the current match/round context.

### Fields (Phase 1)

| Field | Type | Source | Description |
|-------|------|--------|-------------|
| `Round` | `int` | Game rules (Phase 2: events) | Current round number |
| `ScoreCt` | `int` | Game rules | Counter-Terrorist round wins |
| `ScoreT` | `int` | Game rules | Terrorist round wins |
| `Phase` | `MatchPhase` | Derived | Warmup, Live, Freeze, Halftime, Unknown |
| `BombPlanted` | `bool` | Match collector (Phase 2) | Whether bomb is planted |

Phase 1 populates scores and round from `CCSGameRules` when available. Event-driven updates arrive in Phase 2.

### MatchPhase Enum

| Value | Description |
|-------|-------------|
| `Unknown` | Cannot determine phase |
| `Warmup` | Warmup period active |
| `Freeze` | Round freeze time |
| `Live` | Round in progress |
| `Halftime` | Halftime break |
| `GameOver` | Match ended |

---

## Refresh Cycle

`ServerStateRefresher` runs on a timer (default: every 1 second, configurable via `RefreshIntervalSeconds`).

### Refresh Steps

1. Read `Server.MapName`, `Server.MaxPlayers`, `Server.TickedTime`
2. Iterate `Utilities.GetPlayers()` — update or add each player
3. Remove players no longer in `GetPlayers()` result (handles missed disconnect events)
4. Read game rules for scores, round, phase
5. Derive aggregate counts (player count, bot count)

### Why Both Events and Refresh?

| Mechanism | Purpose |
|-----------|---------|
| **Events** | Low-latency join/leave detection; structured log emission |
| **Periodic refresh** | Catch ping/score changes; recover from missed events; update gamemode |

This dual approach matches the architecture in [01-Architecture.md](01-Architecture.md) section 10.

---

## State Diagram

```mermaid
flowchart LR
    subgraph collectors [Collectors]
        PC[PlayerCollector]
        MC[MapCollector]
        SR[ServerStateRefresher]
    end

    subgraph store [StateManager]
        SS[ServerState]
        PS[PlayerState list]
        MS[MatchState]
    end

    subgraph consumers [Consumers Phase 1+]
        HTTP[HttpServer]
        MET[MetricRegistry Phase 4]
    end

    PC --> PS
    MC --> SS
    SR --> SS
    SR --> PS
    SR --> MS

    SS --> HTTP
    PS --> HTTP
    MS --> HTTP
    SS --> MET
    PS --> MET
    MS --> MET
```

---

## Configuration Interaction

| Config Key | State Impact |
|------------|--------------|
| `RefreshIntervalSeconds` | How often `ServerStateRefresher` runs |
| `HttpPort` | No direct state impact |
| `StructuredLoggingEnabled` | Enables join/leave JSON logs (Phase 2) |

See [examples/CS2Observability.json](../examples/CS2Observability.json).

---

## Phase 1 vs Future Phases

| Capability | Phase 1 | Phase 2+ |
|------------|---------|----------|
| Map tracking | Yes | Map change events + counters |
| Player list | Yes | Join/leave structured logs |
| Gamemode | Basic (game rules) | GameModeManager integration |
| Match phase | Basic (game rules) | Event-driven round/bomb tracking |
| Event ring buffer | No | `/events` endpoint |
| Prometheus sync | No | MetricRegistry |

---

## Further Reading

- [03-Project-Structure.md](03-Project-Structure.md) — Module boundaries
- [02-Roadmap.md](02-Roadmap.md) — Milestone timeline
- [01-Architecture.md](01-Architecture.md) — ADRs and data flows
- [Documentation Index](README.md)
