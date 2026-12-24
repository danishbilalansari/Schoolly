# ADR-0002: Modular Monolith & Multi-Tenant PostgreSQL 16 RLS

- **Status:** Accepted
- **Date:** 2026-12-24

## Context
Schoolly serves many independent schools, each with multiple branches (campuses), on shared infrastructure with strict isolation of children's and financial data.

## Decision
1. **Modular monolith:** One deployable API host (`Schoolly.Api`); one project per business module under `src/Modules/*`. Modules may reference only `BuildingBlocks` (enforced by `Schoolly.ArchitectureTests`).
2. **Shared database, shared schema:** PostgreSQL 16+ with `school_id` first in primary keys, composite foreign keys including `school_id`, and `FORCE ROW LEVEL SECURITY`.
3. **Branch scope:** Operational tables carry `campus_id` with a restrictive `branch_scope` policy.
4. **Two non-bypass DB roles:** `school_app` (normal requests) and `school_auth` (authentication/account linking). Neither is superuser, owner, or `BYPASSRLS`.
5. **Per-transaction context:** `set_config('app.school_id', ..., true)`, `set_config('app.user_id', ..., true)`, `set_config('app.campus_scope', ..., true)` inside every transaction; fail closed when missing.

## Consequences
- Strong database-level defense in depth against API bugs.
- Simple deployment and transactional integrity without premature microservices overhead.
