# CS2Observability — HTTP API

REST endpoints served by the plugin on port **9101** (configurable). All JSON responses use `camelCase` property names.

For state field definitions, see [04-Server-State.md](04-Server-State.md). For metrics, see [07-Prometheus.md](07-Prometheus.md).

---

## Base URL

```
http://<host>:9101
```

In Docker, publish `9101:9101` and reach the plugin from the host or monitoring containers.

---

## Endpoints

| Method | Path | Content-Type | Description |
|--------|------|--------------|-------------|
| `GET` | `/health` | `application/json` | Liveness probe |
| `GET` | `/version` | `application/json` | Plugin name and version |
| `GET` | `/status` | `application/json` | Full server + match snapshot |
| `GET` | `/players` | `application/json` | Connected players array |
| `GET` | `/events` | `application/json` | Recent event ring buffer |
| `GET` | `/metrics` | Prometheus text `0.0.4` | Prometheus scrape endpoint |

Unknown paths return `404` with `{"error":"not_found","path":"..."}`.

---

## `GET /health`

**Response 200**

```json
{ "status": "ok" }
```

---

## `GET /version`

**Response 200**

```json
{
  "plugin": "CS2Observability",
  "version": "1.0.0"
}
```

---

## `GET /status`

**Response 200**

```json
{
  "online": true,
  "hostname": "Counter-Strike 2",
  "map": "de_dust2",
  "gamemode": "retakes",
  "serverMode": "competitive",
  "pluginGamemode": "retakes",
  "players": 4,
  "maxPlayers": 64,
  "bots": 9,
  "round": 7,
  "scoreCt": 3,
  "scoreT": 3,
  "phase": "Live",
  "uptime": 528.5,
  "tickrate": 128
}
```

| Field | Type | Description |
|-------|------|-------------|
| `gamemode` | string | Plugin mode when set, else `serverMode` |
| `serverMode` | string | Vanilla CS2 mode (`competitive`, `casual`, …) |
| `pluginGamemode` | string | GameModeManager mode; empty when unavailable |
| `phase` | string | `Unknown`, `Warmup`, `Freeze`, `Live` |

---

## `GET /players`

**Response 200** — JSON array

```json
[
  {
    "steamid": "76561198099123090",
    "name": "Tyreum",
    "team": "Terrorist",
    "score": 0,
    "ping": 24,
    "connectedFor": 120,
    "isBot": false
  }
]
```

---

## `GET /events`

**Query parameters**

| Param | Type | Default | Description |
|-------|------|---------|-------------|
| `limit` | int | all stored | Max events to return (newest first) |

**Response 200** — JSON array

```json
[
  {
    "event": "player_join",
    "ts": "2026-06-28T12:00:00.0000000Z",
    "properties": {
      "player": "Tyreum",
      "steamid": "76561198099123090",
      "team": "T",
      "isBot": "false"
    }
  }
]
```

Event types: `player_join`, `player_disconnect`, `player_team_change`, `map_change`, `gamemode_change`, `round_start`, `round_end`, `bomb_planted`, `bomb_defused`, `bomb_exploded`.

---

## `GET /metrics`

Returns Prometheus text exposition when `MetricsEnabled` is `true`.

When disabled: **404** with `{"error":"metrics_disabled"}`.

---

## Security

No authentication in v1.0. Bind to `*` only inside trusted networks; expose port 9101 via Docker/firewall rules as needed. See [01-Architecture.md](01-Architecture.md#9-security-considerations).

---

## Further Reading

- [09-Configuration.md](09-Configuration.md) — Port and feature toggles
- [07-Prometheus.md](07-Prometheus.md) — Metric catalog
