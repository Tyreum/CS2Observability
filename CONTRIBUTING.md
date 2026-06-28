# Contributing to CS2Observability

Thank you for contributing. This project is documentation-driven — read the relevant `docs/` spec before changing behavior.

---

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download)
- CounterStrikeSharp-compatible CS2 server for manual testing (optional but recommended)

---

## Development workflow

```bash
git clone https://github.com/YOUR_USER/CS2Observability.git
cd CS2Observability
dotnet build -c Release
dotnet test -c Release
```

Build output: `src/CS2Observability/bin/Release/net8.0/`

---

## Project layout

See [docs/03-Project-Structure.md](docs/03-Project-Structure.md).

| Layer | Rule |
|-------|------|
| `State/` | No CSS or HTTP dependencies |
| `Http/` | Reads snapshots only; no game APIs |
| `Events/` | CSS handlers; no blocking I/O |
| `Metrics/` | Sync from state on scrape |

---

## Pull requests

1. Update docs when changing public behavior (API, metrics, config)
2. Add or update unit tests for testable logic
3. Ensure `dotnet test` passes
4. Keep changes focused — one feature or fix per PR
5. Follow existing naming and module boundaries

---

## Version bumps

Update **both**:

- `src/CS2Observability/CS2Observability.csproj` → `<Version>`
- `src/CS2Observability/Models/PluginConstants.cs` → `ModuleVersion`

Add an entry to `CHANGELOG.md`.

---

## Reporting issues

Include:

- Plugin version (`GET /version`)
- CounterStrikeSharp version
- Server setup (Docker / bare metal, modded stack)
- Relevant log lines or `/status` JSON

---

## License

By contributing, you agree that your contributions will be licensed under the [MIT License](LICENSE).
