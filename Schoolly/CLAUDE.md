# Project: Schoolly — Multi-tenant School Management SaaS

## Product
A SaaS used by many independent schools. Each school (tenant) has multiple branches (campuses).
Users: school staff, parents/guardians, students, platform staff. First market: Pakistan (Urdu and English, right-to-left,
PKR, province-specific school and fee rules, bank/wallet/QR payments, SMS and WhatsApp).

## Source of truth (read before any work)
- ../school-management-saas-guides/README.md                         overview, phases, architecture summary
- ../school-management-saas-guides/docs/ENGINEERING-STANDARDS.md     rules for every change
- ../school-management-saas-guides/docs/FEATURES.md                  feature catalogue with IDs
- ../school-management-saas-guides/docs/phases/phase-XX-*.md         per-phase guidance
- ../school-management-saas-guides/docs/ACCESS-CONTROL.md            roles, permissions, scopes, policies
- ../school-management-saas-guides/docs/MULTI-BRANCH.md              branch model
- ../school-management-saas-guides/database/school_saas_schema.sql, seed_access_control.sql

## Stack
Backend: ASP.NET Core on .NET 9, C#, EF Core 9, PostgreSQL 16+, Redis, durable job/queue, OpenTelemetry.
Frontend: React + TypeScript (strict), Vite, TanStack Query, React Hook Form + Zod, generated API client, i18n (English/Urdu, RTL).
Architecture: modular monolith; modules reference each other only through Contracts; custom command/query dispatcher; no AutoMapper.
Runtime risk note: .NET 9 reached end of support Nov 10, 2026. Target framework lives only in `Directory.Build.props`; SDK pinned in `global.json`; keep all APIs compatible with .NET 10.

## Non-negotiable rules
1. Tenancy: every school-owned table has school_id first in its PK; foreign keys include school_id; RLS forced;
   API role is never owner/superuser/BYPASSRLS; set app.school_id, app.user_id, app.campus_scope per transaction; fail closed.
2. Branches: operational tables carry campus_id; branch scope enforced by policy; never accept scope from the client.
3. Authorisation: deny by default; every endpoint declares a catalogue permission; policies are data; no free-form rules.
4. Money: decimal only; invoices immutable; idempotency keys; double-entry; posted entries immutable.
5. Privacy: children's data is sensitive; encrypt national IDs and health data; mask by default; audit sensitive reads; no personal data in logs.
6. Tests: unit, integration, tenant-isolation, branch-scope, architecture tests.
