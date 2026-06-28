# Changelog

All notable changes to CS2Observability are documented here.

Format based on [Keep a Changelog](https://keepachangelog.com/).

---

## [1.0.0] - 2026-06-28

### Added

- CounterStrikeSharp plugin with HTTP server on port 9101
- JSON API: `/health`, `/version`, `/status`, `/players`, `/events`
- Prometheus metrics (`cs2_*` catalog) at `/metrics`
- Structured JSON logs to stdout for Loki
- GameModeManager integration (`serverMode` + `pluginGamemode`)
- Grafana dashboard (`dashboards/cs2-observability.json`)
- Example Prometheus scrape config and alert rules
- GitHub Actions CI and unit tests
- Full documentation set (`docs/00`–`12`)

### Fixed

- Linux HttpListener bind (`*` instead of `0.0.0.0`)
- prometheus-net transitive DLL deployment
- CT/T scores from `CCSTeam.Score`
- Grafana stat panels for map/gamemode/phase info metrics

---

## [0.5.x] - 2026-06

Grafana dashboards, alert examples, dual gamemode tracking.

## [0.4.x] - 2026-06

Prometheus metrics exporter (prometheus-net).

## [0.2.x] - 2026-06

Event collectors, structured logging, `/events`.

## [0.1.x] - 2026-06

Initial plugin skeleton, state management, HTTP stub.

[1.0.0]: https://github.com/YOUR_USER/CS2Observability/releases/tag/v1.0.0
