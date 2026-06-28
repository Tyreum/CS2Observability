# CS2Observability — Releases

---

## Versioning

[Semantic versioning](https://semver.org/): `MAJOR.MINOR.PATCH`

| Version | Meaning |
|---------|---------|
| `1.0.0` | First production release |
| `1.0.x` | Patch — bug fixes, docs |
| `1.x.0` | Minor — new metrics/endpoints (backward compatible) |

Plugin version is defined in:

- `src/CS2Observability/CS2Observability.csproj` (`<Version>`)
- `src/CS2Observability/Models/PluginConstants.cs` (`ModuleVersion`)

Keep both in sync.

---

## Build release package

**Windows (PowerShell):**

```powershell
.\scripts\package-release.ps1
```

**Manual:**

```bash
dotnet build src/CS2Observability/CS2Observability.csproj -c Release
```

Copy from `src/CS2Observability/bin/Release/net8.0/`:

| File | Required |
|------|----------|
| `CS2Observability.dll` | Yes |
| `Prometheus.NetStandard.dll` | Yes |
| `Microsoft.Extensions.ObjectPool.dll` | Yes |
| `Microsoft.Extensions.Http.dll` | Yes |
| `CS2Observability.json` | Yes (from `examples/`) |

Deploy to:

```
csgo/addons/counterstrikesharp/plugins/CS2Observability/
```

---

## GitHub Release checklist

1. Update `CHANGELOG.md`
2. Bump version in `.csproj` and `PluginConstants.cs`
3. `dotnet test -c Release`
4. Run `scripts/package-release.ps1`
5. Tag: `git tag v1.0.0`
6. Create GitHub Release with `dist/CS2Observability-1.0.0.zip`

---

## Distribution note

CS2Observability is distributed as a **CounterStrikeSharp plugin** (DLL bundle), not as a NuGet library. Consumers copy files into the plugin folder; GameModeManager integration uses the server's shared `GameModeManager.Shared` assembly at runtime.

---

## Changelog

See [CHANGELOG.md](../CHANGELOG.md).
