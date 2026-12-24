# Phase 00: Foundations

**Goal:** a running, deployable skeleton with the architecture, pipelines and tooling that every later phase depends on. No business features yet.
**Effort:** 3–4 weeks. **Feature IDs:** none (enables all). Read `../ENGINEERING-STANDARDS.md` first.

## 1. Objectives

- One repository, one solution, one frontend app that build and deploy automatically.
- A health-checked API talking to PostgreSQL with the schema from `database/school_saas_schema.sql` applied.
- Tenant context, authentication hooks and audit plumbing present as empty but tested building blocks.
- Observability and environments ready so Phase 01 is built on solid ground.

## 2. Decisions to record (ADRs)

1. .NET 9 and EF Core 9 (owner's choice; out of support since November 10, 2026), with a recorded risk acceptance, a compensating-controls list, a target upgrade date to .NET 10, and CI builds for both targets; PostgreSQL 16 or later.
2. Modular monolith with module boundaries enforced by tests.
3. Hosting provider and region; managed container service first.
4. Job and queue technology (durable store required).
5. Object storage provider and file scanning approach.
6. Messaging providers (SMS, WhatsApp, email) shortlist.
7. Frontend stack and design system.
8. Branching, versioning and release approach.

## 3. Tasks

### Repository and tooling
- Create the mono-repo layout from the standards (`src/Api`, `src/Modules`, `src/BuildingBlocks`, `web/`, `tests/`, `deployment/`, `docs/`).
- Add `.editorconfig`, analyzers, nullable reference types, central package management, `global.json` pinning the SDK, and a shared `Directory.Build.props` that sets the target framework in one place.
- Pre-commit checks: formatting, secret scanning.

### Backend skeleton
- ASP.NET Core API with minimal-endpoint or controller conventions chosen and documented.
- Dispatcher for commands and queries, validation pipeline, problem-details error handling, correlation IDs.
- Configuration with options validation; secrets from a vault in non-development environments.
- Health endpoints (live, ready) and OpenAPI generation.
- Add `BuildingBlocks`: `ITenantContext`, current-user accessor, clock abstraction, ID generation, outbox table and publisher, idempotency store, audit writer, file storage abstraction, cache abstraction with tenant-prefixed keys.

### Database
- Apply the schema script in a development container. Create `school_app` and `school_auth` login roles that inherit the group roles in the script.
- Implement the connection layer so that every transaction begins with `set_config('app.school_id', ..., true)` and `set_config('app.user_id', ..., true)` (a database command interceptor or a unit-of-work wrapper).
- Decide migration tooling (EF Core migrations or SQL scripts) and make migrations a separate pipeline step run by an owner role.
- Seed script for local data: two schools, a few users per school.

### Frontend skeleton
- Vite + React + TypeScript strict; routing, layout shell, error boundaries, auth provider placeholder.
- Design tokens, theming, light and dark modes, English and Urdu with right-to-left switch, Nastaliq-capable font.
- Typed API client generated from the OpenAPI document; query client with retry and error handling.
- Storybook or an equivalent catalogue for shared components (buttons, forms, tables, dialogs, toasts).
- Testing set-up: Vitest, Testing Library, Playwright, MSW.

### Pipelines and environments
- CI: restore, build, analyzers, unit tests, integration tests using Testcontainers with the real schema, architecture tests, frontend lint and tests, dependency and secret scans, container build.
- CD: deploy to development automatically, staging on approval, production behind manual approval and smoke tests.
- Infrastructure as code for network, database, cache, storage, container service, secrets and monitoring.
- Backups for staging and production databases with a first restore test.

### Observability
- OpenTelemetry traces, metrics and logs exported to your chosen backend.
- Structured logs with correlation ID and school ID (never personal data).
- Dashboards: request rate, error rate, latency, database connections, job queue depth.
- Alert routing to an on-call channel.

## 4. Tenant isolation harness (build it now)

Create a test helper that:
1. Provisions two schools and users in each.
2. Runs a delegate as School A, then verifies School B's rows are invisible, un-updatable and un-deletable, and that cross-school references fail.
3. Runs as the real `school_app` role.

Every later table and endpoint plugs into this harness. Also include tests that prove a missing tenant context returns nothing and that a pooled connection does not carry a previous school.

## 5. Security baseline

- TLS everywhere, secure headers, CORS allow-list, rate limiting middleware.
- No secrets in the repository; automated check in CI.
- Least-privilege cloud roles; separate accounts or subscriptions for production.

## 6. Pakistan notes

- Pick a hosting region with good latency to Pakistan and confirm whether any customer will require local data hosting. Keep the storage and database layers configurable by region.
- Add Urdu fonts and right-to-left tests to the pipeline now; retrofitting is costly.

## 7. Testing

- Unit tests for building blocks (clock, ID, idempotency, cache key builder).
- Integration test: request with valid token sets tenant context; missing token fails closed.
- Architecture test: modules reference only each other's `Contracts`.
- Smoke test: deploy, hit health endpoints, run a sample query.

## 8. Deliverables and definition of done

- [ ] Repository, CI/CD and three environments working.
- [ ] Schema applied by pipeline; roles configured; row-level security verified in CI.
- [ ] Tenant isolation harness green.
- [ ] Observability dashboards and one alert tested.
- [ ] Frontend shell deployed with English/Urdu switching.
- [ ] ADRs written; onboarding guide lets a new developer run everything in under an hour.

## 9. Pitfalls

- Letting the API connect as the database owner (row-level security would be bypassed).
- Setting tenant context at connection level instead of per transaction.
- Postponing right-to-left and Urdu until later.
- Overbuilding infrastructure (Kubernetes, service mesh) before there is load.
