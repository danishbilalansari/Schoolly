# ADR-0001: Runtime Version (.NET 9 with .NET 10 Upgrade Path)

- **Status:** Accepted (with recorded risk)
- **Date:** 2026-12-24

## Context
The project owner requested ASP.NET Core on **.NET 9** with **EF Core 9**. However, .NET 9 reached end of support on **November 10, 2026** (no further security patches).

## Decision
Target `net9.0` for initial development while enforcing strict upgrade hygiene:
1. `<TargetFramework>` is declared **only** in `Directory.Build.props` (enforced by `Schoolly.ArchitectureTests`).
2. SDK is pinned in `global.json` (`9.0.308`, `rollForward: latestPatch`).
3. Use only APIs available in both .NET 9 and .NET 10 (avoid EF Core 10-only features such as named query filters).
4. CI runs `net9.0` (blocking) and `net10.0` (non-blocking) builds.
5. Runtime container runs as non-root (`$APP_UID`) with minimal privileges.

## Consequences
- Moving to .NET 10 (LTS) before general availability is a one-line change in `Directory.Build.props`.
- Until upgraded, compensating controls (WAF, dependency/image scanning, least privilege) are mandatory.
