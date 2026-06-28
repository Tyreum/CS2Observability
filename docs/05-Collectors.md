# CS2Observability — Event Collectors

This document describes the event collectors that capture Counter-Strike 2 game events, update in-memory state, emit structured logs for Loki, and store recent events for the `/events` API.

For state model details, see [04-Server-State.md](04-Server-State.md). For architecture context, see [01-Architecture.md](01-Architecture.md).

---

## Overview

Collectors are the **write path** of CS2Observability. Each collector registers CounterStrikeSharp game event handlers and delegates to shared infrastructure:

```mermaid
flowchart LR
    CSS[CounterStrikeSharp Event] --> Collector
    Collector --> StateManager
    Collector --> EventPublisher
    EventPublisher --> EventStore
    EventPublisher --> EventLogger
    EventLogger --> stdout[Loki via Promtail]
    EventStore --> HttpServer["GET /events"]
```

| Component | Role |
|-----------|------|
| **Collector** | Handles a specific game event category |
| **StateManager** | Updates server, player, or match state |
| **EventPublisher** | Writes to event store + structured log |
| **EventStore** | Ring buffer of recent events (default: 100) |
| **EventLogger** | JSON lines to stdout for Loki |

---

## Collector Inventory

| Collector | Events | State Updated | Structured Log Events |
|-----------|--------|---------------|----------------------|
| `PlayerCollector` | connect, disconnect, team | `PlayerState` | `player_join`, `player_disconnect`, `player_team_change` |
| `MapCollector` | new map | `ServerState.Map` | `map_change` |
| `RoundCollector` | round start/end, freeze end | `MatchState` | `round_start`, `round_end` |
| `MatchCollector` | bomb planted/defused/exploded | `MatchState.BombPlanted` | `bomb_planted`, `bomb_defused`, `bomb_exploded` |
| `ServerStateRefresher` | timer (1s) | all state domains | — |

---

## PlayerCollector

### Events

| CSS Event | Handler | Description |
|-----------|---------|-------------|
| `EventPlayerConnectFull` | `OnPlayerConnectFull` | Player fully connected with name and SteamID |
| `EventPlayerDisconnect` | `OnPlayerDisconnect` | Player left the server |
| `EventPlayerTeam` | `OnPlayerTeam` | Player switched team |

### Behaviour

**On connect:**
1. Resolve SteamID (fallback to `UserId` for bots)
2. Upsert `PlayerState` with `ConnectedAt = now`
3. Publish `player_join` event

**On disconnect:**
1. Read `connectedFor` from current state
2. Remove player from `StateManager`
3. Publish `player_disconnect` event

**On team change:**
1. Update player team in state
2. Publish `player_team_change` event

### CSS Constraint

Event `Userid` and properties must be read synchronously in the handler — never defer access to `Server.NextFrame()`.

---

## MapCollector

### Events

| CSS Event | Handler |
|-----------|---------|
| `EventGameNewmap` | `OnGameNewmap` |

### Behaviour

1. Read current map from `Server.MapName`
2. Update `ServerState.Map`
3. Publish `map_change` with `map` and `previousMap`
4. Trigger immediate state refresh

---

## RoundCollector

### Events

| CSS Event | Handler |
|-----------|---------|
| `EventRoundStart` | `OnRoundStart` |
| `EventRoundEnd` | `OnRoundEnd` |
| `EventRoundFreezeEnd` | `OnRoundFreezeEnd` |

### Behaviour

- **Round start:** set phase to `Live`, read round from `CCSGameRules.TotalRoundsPlayed`, publish `round_start`
- **Round end:** clear bomb planted flag, publish `round_end` with winner and reason
- **Freeze end:** set phase to `Live`

Scores are updated by `ServerStateRefresher` from `CCSTeam.Score` on the `cs_team_manager` entities (same values shown on the in-game scoreboard).

---

## MatchCollector

### Events

| CSS Event | Handler |
|-----------|---------|
| `EventBombPlanted` | `OnBombPlanted` |
| `EventBombDefused` | `OnBombDefused` |
| `EventBombExploded` | `OnBombExploded` |

### Behaviour

Updates `MatchState.BombPlanted` and publishes corresponding structured log events.

---

## ServerStateRefresher

Periodic timer (configurable, default 1 second) that supplements event-driven updates.

### Why a refresher?

| Data | Event-driven? | Refresher needed? |
|------|---------------|-------------------|
| Player join/leave | Yes | Backup for missed events |
| Ping, score | No | Yes |
| Map, gamemode | Partial | Yes |
| Round scores | Partial | Yes (from game rules) |

### Server readiness

The refresher skips work until `Server.MaxPlayers` is accessible (`ServerReadiness.IsGameReady()`). This prevents the `Global Variables not initialized yet` error during plugin load.

---

## Structured Log Format

When `StructuredLoggingEnabled` is `true`, events are written as JSON lines to stdout:

```json
{"source":"CS2Observability","level":"info","event":"player_join","ts":"2026-06-27T06:30:00.0000000Z","player":"Ana","steamid":"76561198000000000","team":"CT","isBot":"false"}
```

### Loki Queries

```logql
# All CS2Observability events
{service_name="cs2-modded-server"} | json | source="CS2Observability"

# Player joins
{service_name="cs2-modded-server"} | json | event="player_join"

# Player disconnects
{service_name="cs2-modded-server"} | json | event="player_disconnect"

# Map changes
{service_name="cs2-modded-server"} | json | event="map_change"

# Round events
{service_name="cs2-modded-server"} | json | event=~"round_.*"
```

---

## Event Types Reference

| Event | Properties |
|-------|------------|
| `player_join` | `player`, `steamid`, `team`, `isBot` |
| `player_disconnect` | `player`, `steamid`, `team`, `connectedFor` |
| `player_team_change` | `player`, `steamid`, `team` |
| `map_change` | `map`, `previousMap` |
| `round_start` | `round`, `timelimit` |
| `round_end` | `round`, `winner`, `reason` |
| `bomb_planted` | `site` |
| `bomb_defused` | — |
| `bomb_exploded` | — |

---

## HTTP API: GET /events

Returns recent events from the in-memory ring buffer.

```bash
curl http://localhost:9101/events
curl http://localhost:9101/events?limit=10
```

Example response:

```json
[
  {
    "event": "player_join",
    "ts": "2026-06-27T06:30:00.0000000Z",
    "properties": {
      "player": "Ana",
      "steamid": "76561198000000000",
      "team": "CT",
      "isBot": "false"
    }
  }
]
```

---

## Configuration

| Key | Default | Description |
|-----|---------|-------------|
| `StructuredLoggingEnabled` | `true` | Emit JSON log lines to stdout |
| `MaxEventHistory` | `100` | Ring buffer size for `/events` |
| `RefreshIntervalSeconds` | `1` | State refresher interval |

See [examples/CS2Observability.json](../examples/CS2Observability.json).

---

## Connection Time Tracking

`PlayerCollector` sets `ConnectedAt` on join. `ServerStateRefresher.ReplacePlayers` preserves `ConnectedAt` for existing players and computes `ConnectedSeconds` on each refresh.

This ensures `/players` and `/status` show accurate connection duration even between join events.

---

## Further Reading

- [04-Server-State.md](04-Server-State.md) — State models
- [02-Roadmap.md](02-Roadmap.md) — Milestone status
- [CounterStrikeSharp Game Events](https://docs.cssharp.dev/docs/features/game-events.html)
- [Documentation Index](README.md)
