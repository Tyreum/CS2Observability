# CS2Observability — Testing

---

## Unit tests

```bash
dotnet test CS2Observability.sln -c Release
```

Location: `tests/CS2Observability.Tests/`

Current coverage focuses on logic that does not require a running CS2 server:

| Area | Tests |
|------|-------|
| `PluginConfiguration.Validate()` | Port, refresh interval, defaults |
| `GamemodeResolver` | Label normalization, display mode precedence |

CounterStrikeSharp game APIs are not unit-tested; validate those on a live server.

---

## Manual verification

### Plugin load

1. Deploy DLLs to `addons/counterstrikesharp/plugins/CS2Observability/`
2. Restart server or `css_plugins reload`
3. Confirm log: `CS2Observability 1.0.0 loaded`

### HTTP

```bash
curl -s http://localhost:9101/health
curl -s http://localhost:9101/status
curl -s http://localhost:9101/metrics | grep '^cs2_'
```

### Prometheus

Target `job=cs2` **UP** at `/targets`. See [08-Grafana.md](08-Grafana.md).

---

## CI

GitHub Actions runs `dotnet build` and `dotnet test` on push/PR. See [11-CI.md](11-CI.md).

---

## Adding tests

- Prefer testing pure helpers (`Utils/`, configuration validation)
- Do not mock CounterStrikeSharp native APIs in unit tests
- Integration tests against a live server are manual until a headless harness exists
