# School Management SaaS: Development Guide

A multi-tenant school management platform for many independent schools, **each with multiple branches**, on one shared database. Schools are separated by `school_id`; branches inside a school are scoped by `campus_id`.
Frontend: React + TypeScript. Backend: ASP.NET Core on .NET 9 with EF Core 9. Database: PostgreSQL.

> **Runtime note:** this package targets .NET 9 as requested. .NET 9 reached end of support on November 10, 2026 (no more security patches); .NET 10 is the long-term-support release. See "Runtime version: .NET 9" in `docs/ENGINEERING-STANDARDS.md` for the risk controls and upgrade plan.

## How to use this package

| File | Purpose |
| --- | --- |
| `README.md` | This overview, phase map and working agreements |
| `docs/ENGINEERING-STANDARDS.md` | Rules every phase must follow (tenancy, API, security, testing, frontend) |
| `docs/FEATURES.md` | Complete feature catalogue with IDs and phase tags |
| `docs/MASTER-PROMPT.md` | Ready-to-use prompts to build the system end to end with an AI assistant or team: project instructions, stage prompts, phase prompt, audits |
| `docs/ACCESS-CONTROL.md` | Roles, permissions, scopes and policy-based authorisation: model, implementation, tests |
| `docs/permissions-catalogue.csv`, `docs/ROLE-MATRIX.md` | 223 permissions and 27 role templates (generated) |
| `docs/MULTI-BRANCH.md` | How multiple schools with multiple branches work: model, access, database enforcement, tests |
| `docs/phases/phase-XX-*.md` | One development guide per phase |
| `database/seed_access_control.sql` | Permission catalogue, role templates, separation-of-duties rules and default policies (run after the schema) |
| `database/school_saas_schema.sql` | PostgreSQL schema with row-level security (tested on PostgreSQL 16) |

Read the standards first. Then work through phases in order. Each phase README lists objectives, scope, prerequisites, data model, backend and frontend guidelines, security checks, Pakistan notes, tests and a definition of done.

## Phase map

| Phase | Name | Outcome | Effort* |
| --- | --- | --- | --- |
| 00 | Foundations | Repo, CI/CD, environments, architecture skeleton, observability | 3–4 weeks |
| 01 | Platform, tenancy, identity | Schools, sign-in, roles, audit, isolation proof | 6–8 weeks |
| 02 | School setup, students, admissions | Academic structure, student records, imports | 6–8 weeks |
| 03 | Academics, timetable, attendance | Daily teaching operations | 6–8 weeks |
| 04 | Exams, results, promotion | Marks, report cards, promotion, certificates | 6–8 weeks |
| 05 | Fees, payments, accounting | Challans, 1Bill/Raast, ledger | 8–10 weeks |
| 06 | Communication and portals | Notices, SMS/WhatsApp, parent/student/teacher portals | 6–8 weeks |
| 07 | HR and payroll | Staff lifecycle, leave, payroll | 6–8 weeks |
| 08 | Campus operations | Library, transport, hostel, inventory, health, discipline | 8–10 weeks |
| 09 | Learning and public presence | LMS, online exams, website, alumni, helpdesk | 6–8 weeks |
| 10 | Analytics, workflow, integrations, AI | Report builder, approvals, public API, AI assistant | 6–8 weeks |
| 11 | Hardening and launch | Load, security, recovery, rollout | 4–6 weeks |

*Indicative, for a team of five to seven engineers plus a designer and QA. Re-estimate after Phase 0.

**Suggested first release:** Phases 00 to 03, the attendance and absence-alert parts of 06, and the fee parts of 05. Run a pilot with two or three schools. Complete exams (04) before the first result season.

## Architecture in one page

- **Modular monolith.** One deployable API; one module per business area with its own folders, tables and public contract. Modules never reach into one another's internals.
- **Shared database, shared schema.** Every school-owned table has `school_id` as the first column of its primary key. Foreign keys include `school_id`. Row-level security is forced on every table.
- **Two database roles.** `school_app` serves normal requests, `school_auth` serves sign-in and account linking. Neither can bypass row-level security.
- **Branches.** A school has one or more branches (`campus_id`). Operational rows carry the branch; a restrictive policy limits each user to their branches. Rows with no branch are school-wide.
- **Per-request context.** The API reads the school from the signed token, checks membership, and sets `app.school_id`, `app.user_id` and `app.campus_scope` (`all` or a list of branch IDs) inside each transaction.
- **Everything else carries the school too:** cache keys, file paths, queue messages, background jobs, real-time groups, search filters and exports.

## Working agreements

1. Trunk-based development, short-lived branches, pull requests with at least one review.
2. A feature is done only when its definition of done in the phase README is met.
3. Any change that touches tenant data needs a tenant-isolation test.
4. Every schema change is a reviewed, backward-compatible migration.
5. Decisions that change the architecture are recorded as short architecture decision records in `docs/adr/`.
6. Estimates and scope are reviewed at the end of each phase.

## Before you write code

Settle these and record them as ADRs:

- First province and whether you also serve other boards (matric, intermediate, Cambridge, Aga Khan, federal).
- Hosting provider and data location.
- Payment model: each school with its own biller account, or a central aggregator arrangement.
- SMS and WhatsApp providers.
- Pricing unit (per student, per school or per module).
- Team size, which sets realistic phase lengths.

## Disclaimer

Legal, tax and regulatory notes (data protection, school fee rules, payroll statutory contributions, sales tax on services) are starting points. Confirm them with local counsel and an accountant before launch.
