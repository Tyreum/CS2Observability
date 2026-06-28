# Docker deployment

CS2Observability runs **inside** the CS2 game container. This guide covers port mapping and connecting to an external Prometheus/Grafana stack (e.g. `~/monitoring/` on [kus/cs2-modded-server](https://github.com/kus/cs2-modded-server)).

---

## CS2 container

### Port mapping

Add to your CS2 `docker-compose.yml`:

```yaml
services:
  cs2-modded-server:
    ports:
      - "9101:9101/tcp"
```

The plugin binds to `*` (all interfaces) inside the container by default.

### Plugin files

Mount or copy into the container:

```
custom_files/addons/counterstrikesharp/plugins/CS2Observability/
├── CS2Observability.dll
├── Prometheus.NetStandard.dll
├── Microsoft.Extensions.ObjectPool.dll
├── Microsoft.Extensions.Http.dll
└── CS2Observability.json
```

### Verify from inside the container

```bash
docker exec -it cs2-modded-server curl -s http://localhost:9101/health
```

---

## Prometheus (separate container)

Prometheus cannot use `localhost` to reach the CS2 plugin — that points at itself.

| Setup | Scrape target |
|-------|---------------|
| CS2 port published on host (`9101:9101`) | Docker bridge gateway, e.g. `172.26.0.1:9101` |
| Same Docker network as CS2 | `cs2-modded-server:9101` |

Example: [examples/prometheus-scrape.yml](../examples/prometheus-scrape.yml)

Reload Prometheus after editing config:

```bash
cd ~/monitoring && docker compose kill -s SIGHUP prometheus
```

---

## Grafana

Import [dashboards/cs2-observability.json](../dashboards/cs2-observability.json). See [docs/08-Grafana.md](../docs/08-Grafana.md).

---

## Loki / Promtail

Enable structured logging in config:

```json
"StructuredLoggingEnabled": true
```

Promtail should ship CS2 container stdout with `service_name` matching your Grafana variable (e.g. `cs2-modded-server`).

---

## Reference stack topology

```
┌─────────────────────┐     scrape      ┌──────────────┐
│  cs2-modded-server  │ ◄────────────── │  Prometheus  │
│  :9101 /metrics     │                 └──────┬───────┘
└─────────┬───────────┘                        │
          │ stdout                           ▼
          ▼                              ┌──────────┐
     ┌─────────┐                         │ Grafana  │
     │ Promtail│ ──────────────────────►└──────────┘
     └────┬────┘        Loki
          ▼
       ┌──────┐
       │ Loki │
       └──────┘
```

---

## Further Reading

- [README.md](../README.md) — Quick start
- [docs/09-Configuration.md](../docs/09-Configuration.md) — Plugin options
- [docs/12-Releases.md](../docs/12-Releases.md) — Build and package
