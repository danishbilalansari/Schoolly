# Engineering Standards

These rules apply to every phase. A pull request that breaks one should not be merged.

## Runtime version: .NET 9

This package targets **.NET 9 and EF Core 9**, as requested by the project owner.

> **Support notice.** .NET 9 reached end of support on November 10, 2026, so it no longer receives security or bug-fix patches. .NET 10 is the current long-term-support release. Building a new multi-school platform that holds children's data on an unsupported runtime is a risk you accept knowingly. Record it as an ADR with an owner and a date.

How to manage the risk:

1. **Keep the upgrade cheap.** Pin the SDK in `global.json`, set the target framework in one shared `Directory.Build.props`, use only APIs that exist in both .NET 9 and .NET 10, and run CI builds against both targets (a `net9.0` build and a non-blocking `net10.0` build).
2. **Set an upgrade deadline.** Plan the move to .NET 10 before the first public launch, ideally during Phase 00 to Phase 01 while there is little code.
3. **Compensating controls until then:** scan container base images and dependencies on every build and daily; rebuild images from the newest available base; keep the API behind a web application firewall; run the API as a non-root user with a read-only file system and minimal network access; monitor for published runtime vulnerabilities; keep third-party packages current.
4. **Avoid version-locked features.** EF Core 9 does not have EF Core 10 additions (for example named query filters), so keep one combined tenant query filter per entity and rely on database row-level security as the main wall.
5. **Re-run the isolation and authorisation suites** after the upgrade; they are the safety net.

## 1. Tenancy rules (non-negotiable)

1. Every school-owned table has `school_id uuid NOT NULL` as the first primary key column and forced row-level security.
2. Every foreign key between school-owned tables includes `school_id`. Never reference another school's row.
3. The school comes only from the validated token and membership check. Never from a request body, query string or header on its own.
4. The API database role must not be a superuser, the table owner, or have `BYPASSRLS`.
5. Set tenant context with `set_config('app.school_id', value, true)` inside each transaction so pooled connections cannot carry it over.
6. If context is missing, queries must return nothing or fail. Never fall back to "all schools".
7. EF Core query filters are a second layer, not the only one. Never expose `IgnoreQueryFilters()` outside a small, reviewed administrative path.
8. `ExecuteUpdate`, `ExecuteDelete`, raw SQL, bulk imports and report queries must be reviewed for tenant scope. Row-level security still protects them, but tests must prove it.
9. Include `school_id` in cache keys, file paths (`schools/{schoolId}/...`), message metadata, job payloads, SignalR groups, search filters and AI retrieval filters.
10. Platform administrators use a separate, narrow, audited path for cross-school reads (usage, billing). They never use the school path.
11. Support access to a school is time-limited, approved by the school and logged.
12. Every new table is added to the isolation test suite on the day it is created.

### Branch rules (schools with several branches)

13. Operational tables carry `campus_id` (NOT NULL when the record belongs to one branch, NULL when school-wide). Add the column and the branch policy to every new operational table.
14. Branch scope is set per transaction as `app.campus_scope` (`all` or a comma-separated list of branch IDs) from `school_memberships.all_campuses` and `user_campus_access`. Never accept it from the client. Missing scope must hide branch rows.
15. Keep branches consistent with their parents: use composite foreign keys or triggers (for example an enrolment's branch equals its section's branch).
16. Every list, report, export, search, cache key, notification audience and file path that can be branch-limited must honour branch scope. Add branch filters to the UI and the API.
17. Users never widen their own scope. Changing `all_campuses` or `user_campus_access` needs a high permission and is audited.
18. Branch tests accompany school tests: a Branch 1 user cannot read, write or create Branch 2 data.

## 2. Backend

### Structure

```
src/
  Api/                 ASP.NET Core host, endpoints, middleware, composition
  Modules/
    <Module>/
      Domain/          entities, value objects, rules, domain events
      Application/     commands, queries, handlers, validators, DTOs
      Infrastructure/  EF mappings, repositories (only where useful), integrations
      Contracts/       the only types other modules may use
  BuildingBlocks/      tenancy, auth, persistence, outbox, jobs, caching, files, observability
tests/
  Unit/ Integration/ Architecture/ TenantIsolation/ Performance/
```

- Enforce module boundaries with architecture tests (for example NetArchTest): a module may reference another only through `Contracts`.
- Use a small custom command and query dispatcher. Keep handlers thin; keep rules in the domain.
- Use DDD and CQRS where rules are rich (fees, payroll, exams, accounting). Plain, simple handlers are fine for record management. Do not apply heavy patterns everywhere.
- EF Core already provides unit of work. Add repositories only to hide complex queries.
- Map by hand between entities and DTOs.

### API conventions

- REST over HTTPS, JSON, versioned (`/api/v1/...`).
- Errors use RFC 9457 problem details with a stable `code` field.
- List endpoints use pagination (cursor preferred for large tables), sorting and filtering whitelists.
- Money is a decimal with currency; store amounts as `numeric(14,2)`. Never use floating point for money.
- Dates and times: store timestamps in UTC; school time zone applies at display. Dates without time (birth date, due date) are plain dates.
- Money-moving and message-sending endpoints accept an `Idempotency-Key` and store it with a unique constraint.
- Use optimistic concurrency on records that several people edit (use PostgreSQL `xmin` or a version column). Return 409 on conflict.
- Publish an OpenAPI document and generate the frontend client from it.

### Persistence

- Migrations are version controlled, reviewed and tested against a copy of production-like data.
- Make changes backward compatible (add, backfill, switch, remove in separate releases).
- Do not apply migrations automatically from every application instance. Run them as a controlled deployment step.
- Index for real queries: `(school_id, ...)` leading columns. Check execution plans on large tables.
- Soft delete only where history matters. Financial and academic records are never hard-deleted.
- Partition very large tables (attendance, audit) by date only, not by school.

### Reliability

- Use the outbox pattern: write domain events in the same transaction, publish afterwards.
- Background work uses a durable queue or job store with retries, backoff and a dead-letter view. In-memory tasks are not enough for money or messages.
- Jobs carry `school_id` and restore tenant context before running.
- Handlers must be idempotent. Duplicate delivery must not double-charge or double-send.
- Log with correlation IDs; never log passwords, tokens, national ID numbers or health details.

### Security

- Short-lived access tokens, rotating refresh tokens stored hashed, lockout and rate limits on sign-in.
- Authorization is policy-based: permission (what) plus scope (whose data). Teachers see assigned sections; parents see linked children.
- Validate every input on the server. Encode output. Use parameterized queries only.
- Upload rules: size and type limits, content sniffing, virus scanning, private storage, short-lived signed links.
- Secrets live in a vault, never in the repository.
- Encrypt especially sensitive fields (national ID numbers, health notes) at the application level.

## 3. Frontend (React + TypeScript)

- TypeScript strict mode, Vite, React Router, TanStack Query for server state, React Hook Form with Zod for forms, a typed client generated from OpenAPI.
- Organize by feature: `features/<module>/{api,components,pages,hooks,types}`; share only genuinely common components.
- Use a design system (Tailwind with an accessible component library). Define tokens for colour, spacing and type before building screens.
- Hide or disable actions the user cannot perform, but never treat the UI as security.
- Every table is paginated, sortable and filterable server-side; virtualize large lists.
- Internationalization from day one: English and Urdu, with right-to-left layout and a Nastaliq-capable font. Use logical CSS properties (`margin-inline-start`) instead of left and right.
- Accessibility: keyboard use, focus states, labels, contrast, WCAG 2.2 AA as the target.
- Low-bandwidth friendliness: code splitting by route, small bundles, skeleton loading, retry with backoff, optimistic updates only where safe.
- Offline-tolerant attendance: queue marks locally and sync with idempotency keys.
- Test with Vitest and Testing Library for components, Playwright for end-to-end flows, and mock the network with MSW.

## 4. Testing strategy

| Layer | Tooling | Rule |
| --- | --- | --- |
| Unit | xUnit, FluentAssertions-style asserts | Domain rules and calculations (fees, grades, payroll) have heavy coverage |
| Integration | WebApplicationFactory, Testcontainers (PostgreSQL) | Use the real database engine and real row-level security |
| Tenant isolation | Shared harness | For every endpoint: School A cannot read, change, delete or reference School B's data |
| Architecture | NetArchTest | Module boundaries and layering |
| Contract | OpenAPI diff | No breaking changes without a version bump |
| End to end | Playwright | One path per role per phase |
| Performance | k6 | Peak scenarios (morning attendance, result day, fee deadline) |
| Security | Dependency scanning, static analysis, periodic penetration test | Findings tracked to closure |

Tests must run as the real application database role, never as the owner.

## 5. Delivery

- CI on every pull request: build, analyzers, unit and integration tests, architecture and isolation tests, dependency and secret scanning.
- Environments: development, test, staging (production-like), production. Staging uses anonymized data only.
- Containers via Docker; begin with a managed container service. Move to Kubernetes only when you have a reason.
- Observability: OpenTelemetry traces, metrics and logs; dashboards and alerts for error rate, latency, queue depth, job failures, database load and per-school usage.
- Release with feature flags per school; roll out to pilot schools first.
- Backups with point-in-time recovery; rehearse restores, including restoring one school's data without touching others.

## 6. Definition of ready and done

**Ready:** user story, acceptance criteria, roles and permissions, data fields, edge cases, mock-ups and tenant impact are written.

**Done:**
- Code reviewed and merged with passing CI.
- Unit, integration, isolation and end-to-end tests added.
- Permissions and audit events implemented.
- Migrations reviewed; indexes checked.
- English and Urdu strings present; accessibility checked.
- Metrics, logs and alerts added where relevant.
- Documentation and API reference updated.
- Product owner has accepted it on staging.

## 7. Pakistan baseline

- Currency PKR, configurable per school; Urdu and English; right-to-left support.
- Provincial differences in school registration and fee rules are configuration, not code branches.
- No enacted national data protection law yet; build to the draft's principles (consent, retention, access, correction, restricted sensitive data) so you can comply when it arrives.
- Plan for cash counters, family challans, bank and wallet payments, unreliable power and mobile data.

## 8. Authorisation standards

Full guidance is in `ACCESS-CONTROL.md`. The rules every pull request must respect:

1. Deny by default: every endpoint declares a catalogue permission; an architecture test fails the build otherwise.
2. Check permission, scope and policy on the server. The UI only hides and disables.
3. List endpoints filter in the query using scope specifications; never filter in memory.
4. Sensitive permissions (salary, identity numbers, health, counselling, period close, refunds, role changes) require audit and step-up where flagged.
5. Schools configure roles and policy parameters; they never create permission names or free-form rules.
6. Users cannot grant more than they hold or widen their own scope; the last owner cannot be removed.
7. Role, grant, override or branch-access changes bump `permissions_version` so cached access is refreshed.
8. Exports, search, reports and AI features apply the same permission, scope and field masking as the screens.
9. New features add their permissions, default role grants, policies and permission tests in the same pull request.
