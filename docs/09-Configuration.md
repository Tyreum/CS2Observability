# CS2Observability — Configuration

Plugin configuration file: `CS2Observability.json` in the plugin directory (alongside `CS2Observability.dll`).

Sample: [examples/CS2Observability.json](../examples/CS2Observability.json)

---

## Options

| Key | Type | Default | Description |
|-----|------|---------|-------------|
| `HttpPort` | int | `9101` | HTTP listen port |
| `HttpBindAddress` | string | `"*"` | Bind address. Use `*` on Linux Docker (not `0.0.0.0`) |
| `MetricsEnabled` | bool | `true` | Enable `GET /metrics` |
| `StructuredLoggingEnabled` | bool | `true` | JSON event lines to stdout (Loki) |
| `UseGameModeManager` | bool | `true` | Read plugin gamemode from GameModeManager API |
| `RefreshIntervalSeconds` | int | `1` | State refresh timer interval |
| `MaxEventHistory` | int | `100` | Ring buffer size for `/events` (min `10`) |

---

## Validation

Invalid configuration prevents plugin load:

- `HttpPort` must be `1`–`65535`
- `RefreshIntervalSeconds` ≥ `1`
- `MaxEventHistory` ≥ `10`
- `HttpBindAddress` non-empty

If the JSON file is missing, defaults are used.

---

## Docker

Expose the HTTP port in your CS2 container:

```yaml
ports:
  - "9101:9101/tcp"
```

See [docker/README.md](../docker/README.md) for full integration notes.

---

## GameModeManager

When `UseGameModeManager` is `true` and [GameModeManager](https://github.com/nickj609/GameModeManager) is installed, the plugin reads the active custom mode (`retakes`, `surf`, etc.) via the Shared API. Set to `false` on servers without GameModeManager.

---

## Further Reading

- [04-Server-State.md](04-Server-State.md) — What refresh updates
- [06-HTTP-API.md](06-HTTP-API.md) — HTTP endpoints
