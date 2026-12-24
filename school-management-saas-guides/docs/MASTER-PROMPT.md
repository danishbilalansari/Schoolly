# Master Prompt Pack: Building the School Management SaaS End to End

Use these prompts with an AI coding assistant working inside your repository (for example Claude Code), or hand them to a team as work briefs. They are designed to be run **in order, one stage at a time, with human review between stages**.

## 0. How to use this pack

1. Create the repository and copy this whole package into it (`docs/`, `database/`, `README.md`).
2. Paste **Section 1** into the assistant's project instructions file (`CLAUDE.md` or `AGENTS.md`). It stays active for every session.
3. Run the **stage prompts** in Section 2, in order. After each stage, review the output against its acceptance checklist before continuing.
4. For Phases 01 to 11 use the **phase execution prompt** (Section 3) with the phase number filled in. Run each phase in small slices (one module or one workflow at a time), not in one giant request.
5. Run the **audit prompts** (Section 4) at every phase end and before every release.
6. Keep decisions and progress in the repository (`docs/adr/`, `docs/progress/`), not in chat. The repository is the assistant's memory.

Human checkpoints are mandatory at: architecture decisions, database migrations, authorisation rules, money and payroll logic, payment integrations, security reviews, and anything touching children's data.

---

## 1. Persistent project instructions (paste into CLAUDE.md or AGENTS.md)

```
# Project: Multi-tenant School Management SaaS

## Product
A SaaS used by many independent schools. Each school (tenant) has multiple branches (campuses).
Users: school staff, parents/guardians, students, platform staff. First market: Pakistan (Urdu and English, right-to-left,
PKR, province-specific school and fee rules, bank/wallet/QR payments, SMS and WhatsApp).

## Source of truth (read before any work)
- README.md                         overview, phases, architecture summary
- docs/ENGINEERING-STANDARDS.md     rules for every change
- docs/FEATURES.md                  feature catalogue with IDs (use the IDs in commits, tests and docs)
- docs/phases/phase-XX-*.md         per-phase guidance
- docs/ACCESS-CONTROL.md            roles, permissions, scopes, policies
- docs/MULTI-BRANCH.md              branch model
- docs/permissions-catalogue.csv, docs/ROLE-MATRIX.md
- database/school_saas_schema.sql, database/seed_access_control.sql
If code and documents disagree, stop and raise it; do not silently choose.

## Stack
Backend: ASP.NET Core on .NET 9, C#, EF Core 9, PostgreSQL 16+, Redis, durable job/queue, OpenTelemetry.
Frontend: React + TypeScript (strict), Vite, TanStack Query, React Hook Form + Zod, generated API client, i18n (English/Urdu, RTL).
Architecture: modular monolith; modules reference each other only through Contracts; custom command/query dispatcher; no AutoMapper.
Runtime: the owner chose .NET 9, which is out of support since November 10, 2026 (no security patches). Treat this as a recorded risk:
- set the target framework only in Directory.Build.props; pin the SDK in global.json;
- use only APIs available in both .NET 9 and .NET 10; CI builds net9.0 (blocking) and net10.0 (non-blocking);
- scan images and dependencies on every build and daily; run as non-root with minimal privileges; keep a WAF in front;
- do not use EF Core 10-only features (for example named query filters); use one combined tenant filter plus database row-level security;
- plan the upgrade to .NET 10 early (before first public launch) and raise it in every phase report.

## Non-negotiable rules
1. Tenancy: every school-owned table has school_id first in its primary key; foreign keys include school_id; row-level security forced;
   API role is never owner/superuser/BYPASSRLS; set app.school_id, app.user_id, app.campus_scope per transaction; fail closed.
2. Branches: operational tables carry campus_id; branch scope enforced by policy; never accept scope from the client.
3. Authorisation: deny by default; every endpoint declares a catalogue permission; list queries filter in SQL using scope specs;
   policies are data; no free-form rules from schools; users cannot escalate privileges.
4. Money: decimal only; invoices immutable; idempotency keys; double-entry; posted entries immutable.
5. Privacy: children's data is sensitive; encrypt national IDs and health data; mask by default; audit sensitive reads; no personal data in logs.
6. Every new table or endpoint gets a tenant-isolation test the same day. Every new feature gets permissions, default role grants,
   policies (if needed), audit events, English and Urdu strings, and tests in the same change.
7. Never invent external provider APIs, statutory tax rates or legal rules. Where unknown, create a clearly marked TODO with
   what must be verified, and make the value configurable.
8. Secrets never in the repository. Migrations are reviewed, backward compatible and run by the pipeline, not at app start.

## Working method
- Plan first: restate the task, list assumptions, list files to change, list tests. Wait for approval on architecture, schema,
  authorisation or money changes.
- Work in small, reviewable commits. One module or workflow per change set. Reference feature IDs (for example FEE-10).
- Run build, lint, unit, integration, tenant-isolation and architecture tests before declaring done. Report actual results.
- If a requirement is ambiguous, ask one precise question or record an assumption in an ADR; do not guess silently.
- Keep documents in sync: update the phase README progress, ADRs and API docs when behaviour changes.
- Prefer simple solutions; apply DDD/CQRS only where rules are rich (fees, payroll, exams, accounting).

## Definition of done
Code reviewed; tests added and passing (unit, integration, isolation, e2e where relevant); permissions and audit in place;
migrations reviewed; indexes checked; English/Urdu strings; accessibility checked; metrics/logs added; docs updated; acceptance criteria met.

## Communication
Be concise. End each task with: what changed, how it was verified (commands and results), open questions, risks, next step.
```

---

## 2. Stage prompts (run once each, in order)

### Stage A: Orientation and gap analysis

```
Read every file in README.md, docs/ and database/. Then produce docs/progress/00-orientation.md containing:
1. A one-page summary of the product, architecture, tenancy, branch and access-control models in your own words.
2. A traceability table: every feature ID in docs/FEATURES.md mapped to its phase and the schema tables that support it.
   Flag features with no table, tables with no feature, and phases that reference tables not yet in the schema.
3. A list of contradictions, ambiguities and missing decisions across the documents, each with a recommended resolution.
4. A list of artifacts the project still needs that these documents do not contain (see the "Missing artifacts" list below),
   with a proposed order and effort estimate.
5. The questions that need a human answer before Stage B (target province(s), hosting provider and region, payment model,
   SMS/WhatsApp providers, pricing unit, team size, launch date, pilot schools).
Do not write application code in this stage.
Missing artifacts to check for: architecture diagrams, ADRs, API contract, full ER diagram, UX design system and wireframes,
infrastructure as code, CI/CD pipeline files, threat model, test plans, data migration playbook, privacy and retention policy,
runbooks, support tooling spec, backlog of epics and stories, user documentation.
```
**Review:** answers to the open questions; agree the missing-artifact list.

### Stage B: Architecture, decisions and security design

```
Using the approved Stage A output, create the following under docs/architecture/ and docs/adr/:
1. ADRs (one file each, context/decision/consequences/status) for: runtime version (.NET 9 risk acceptance, compensating controls, upgrade date and owner); hosting and region; database and extensions; job/queue technology;
   file storage and scanning; messaging providers and failover; payment model (school-owned biller vs central collection);
   frontend stack and design system; mobile strategy (PWA first); observability stack; branching and release strategy; secrets management;
   search approach; PDF generation approach including Urdu (Nastaliq) shaping; caching and invalidation; multi-region stance.
2. C4 diagrams in Mermaid: system context, containers, and components for the API (modules and their Contracts), plus deployment topology
   for development, staging and production.
3. Module map: each module, its owned tables, public contracts, events it publishes and consumes, and its permissions (from the catalogue).
4. Request lifecycle sequence diagrams: sign-in and school switch; a normal tenant request (token, membership, scope, transaction context,
   authorisation, query, audit); a payment notification; a background job carrying tenant context; a report export.
5. Threat model (STRIDE per container and per data flow) covering: cross-tenant leakage, cross-branch leakage, privilege escalation,
   token theft, payment webhook forgery, SMS fraud, file upload abuse, public form abuse, support-access abuse, AI prompt injection,
   insider misuse of children's data. For each threat: mitigation, test, owner.
6. Data classification and retention table: every data category, sensitivity, encryption, retention period, deletion method, who may access.
7. Non-functional requirements with measurable targets (availability, latency by endpoint class, peak concurrency scenarios,
   recovery objectives, message throughput, report times) and how each is tested.
8. A capacity model for 500,000 registered users across hundreds of schools: connections, rows per table per year, storage, queue throughput,
   cost drivers, and the first three scaling steps you would take.
Do not write application code. List every assumption and every question for a human.
```
**Review:** architecture review meeting; sign off ADRs and the threat model.

### Stage C: Delivery plan and backlog

```
From docs/FEATURES.md and the phase guides, create docs/progress/backlog/ with one file per phase containing epics and user stories.
Each story: ID, feature ID(s), role(s), "as a / I want / so that", acceptance criteria in Given/When/Then, permissions required,
branch/tenant considerations, audit events, notifications, edge cases, data fields, test cases, and size (S/M/L).
Also create docs/progress/roadmap.md: a release plan with milestones, dependencies, critical path, risks and a pilot plan.
The first release is Phases 00 to 03, fee collection from Phase 05 and absence alerts from Phase 06. Do not write application code.
```
**Review:** product owner and a pilot school's principal and accountant review the stories.

### Stage D: UX design system and key flows

```
Create docs/design/ with: a design system (tokens for colour, type, spacing; components; states; accessibility rules to WCAG 2.2 AA),
bilingual (English/Urdu, right-to-left) guidelines including font choice and numerals, low-bandwidth rules, and mobile-first patterns.
Produce text wireframes or Mermaid flows for the critical flows: attendance marking (offline), student admission, fee collection at
the counter, parent payment, marks entry, report card publication, role and branch administration, branch switching.
List every screen per role with the permissions that reveal it. Do not write application code.
```
**Review:** test wireframes with real teachers, parents and cashiers.

---

## 3. Phase execution prompt (reuse for Phases 00 to 11)

Replace `{{PHASE}}` with the phase number and `{{SLICE}}` with one module or workflow (for example "fee plans and bulk invoicing").

```
Work on Phase {{PHASE}}, slice: {{SLICE}}.

1. ORIENT
   Read docs/phases/phase-{{PHASE}}-*.md, the relevant rows of docs/FEATURES.md, docs/ENGINEERING-STANDARDS.md, docs/ACCESS-CONTROL.md,
   docs/MULTI-BRANCH.md, the ADRs, and the backlog file for this phase. Summarise the slice, the feature IDs, the stories, and your assumptions.

2. PLAN (stop for approval before coding if the change touches schema, authorisation, money, or public endpoints)
   - Tables to add or change (migrations), with school_id, campus_id, constraints, indexes, row-level security and branch policy.
   - Domain model, commands, queries, events, background jobs, state machines.
   - API endpoints (method, path, permission, request and response, errors, idempotency, pagination).
   - Permissions to add to the catalogue, default role grants, policies and parameters, scope specifications, audit events, masking rules.
   - Frontend screens, routes, components, states, English/Urdu strings, offline behaviour, accessibility notes.
   - Test plan: unit, integration (real PostgreSQL with the application role), tenant isolation, branch scope, permission matrix, e2e, performance.
   - Risks and open questions.

3. IMPLEMENT (small commits)
   a. Migration and seed data; update the isolation test harness for every new table.
   b. Domain and application code; handlers thin, rules in the domain; money and calculations as pure, heavily tested code.
   c. Endpoints with declared permissions; list endpoints filter in SQL via scope specifications.
   d. Policies and obligations (step-up, reason, audit, masking).
   e. Background jobs with tenant context, idempotency and retries; outbox events.
   f. Frontend: generated client, screens, forms with Zod, permission-aware UI, loading/error/empty states, English and Urdu, RTL.
   g. Observability: logs with correlation ID and school ID, metrics, alerts for new failure modes.

4. VERIFY
   Run and report results for: build, lint, unit tests, integration tests, tenant isolation tests, branch scope tests, permission matrix tests,
   architecture tests, frontend tests, e2e for the main path, and a performance check against the stated target.
   Include negative tests (another school, another branch, missing permission, wrong state, duplicate request, expired access).

5. DOCUMENT
   Update the phase README progress section, API reference, ADRs if decisions changed, user-facing help text, and the traceability table.

6. REPORT
   What changed (by feature ID), how it was verified (commands and outcomes), deviations from the plan, open questions,
   security and privacy considerations, risks, and the next slice.

Constraints: follow docs/ENGINEERING-STANDARDS.md exactly; do not invent provider APIs or statutory rates; keep rules configurable;
never loosen a test to make it pass; ask when blocked.
```

### Phase focus notes (append to the prompt for the matching phase)

**Phase 00 Foundations.** Deliver: repository layout, solution and web app, CI/CD, three environments as code, schema applied by pipeline, application and auth database roles, per-transaction context setting, tenant isolation harness, OpenTelemetry, English/Urdu RTL shell, onboarding guide. Acceptance: a new developer runs everything in under an hour; isolation harness green in CI; restore test performed on staging.

**Phase 01 Platform, tenancy, identity.** Deliver: platform console, school provisioning (`provision_access`), sign-in with MFA and school switching, permission catalogue constants, effective permissions with versioned cache, endpoint permission attribute plus architecture test, role/assignment/branch-access screens, audit viewer, approval engine, first policies. Acceptance: isolation and branch-scope suites green for all tables; stale-permission test passes; no endpoint without a declared permission.

**Phase 02 Setup, students, admissions.** Deliver: setup wizard, branches, students/guardians/families, enrolment history, admissions funnel with public form, import tool with preview and rollback, certificates and ID cards. Acceptance: realistic Excel from a pilot school imports with clear errors; student record never loses history; public endpoints reveal nothing across schools.

**Phase 03 Academics, timetable, attendance.** Deliver: assignments, lesson plans, timetable with conflict checks and versions, substitutions, offline attendance, locks and corrections, leave, absence alerts, partition maintenance. Acceptance: 30,000 marks submitted within the morning window; no duplicate alerts; partition RLS verified.

**Phase 04 Exams and results.** Deliver: exam setup, scheduling, marks grid with locks, calculation engine as a pure library with golden tests from real sheets, bilingual report cards, controlled publication, re-check, promotion. Acceptance: results match the school's manual sheets; 5,000 report cards generated in target time; parents never see unpublished results.

**Phase 05 Fees, payments, accounting.** Deliver: fee plans, family challans, bulk invoicing, counter and day-close, payment notification endpoints (bill inquiry and confirmation) against the chosen aggregator's real specification, reconciliation, refunds, ledger, period close, province fee-rule checks. Acceptance: ledger equals fee reports; duplicate and out-of-order notifications handled; accountant sign-off. Verify every external provider specification from its official documentation before coding.

**Phase 06 Communication and portals.** Deliver: notification pipeline with failover and credits, templates (English/Urdu, WhatsApp approval states), announcements, safe messaging, parent/student/teacher portals as PWA, online payment from portal. Acceptance: emergency messages never delayed by bulk sends; parent with children in different branches sees all of them.

**Phase 07 HR and payroll.** Deliver: HR records, leave, rosters, recruitment, payroll with configurable statutory rules, run lifecycle with maker-checker, payslips, bank files, ledger posting. Acceptance: two months of a pilot school's payroll reproduced and signed off by an accountant; salary data invisible without permission everywhere.

**Phase 08 Campus operations.** Deliver in slices: health/discipline/front office, transport (with GPS ingestion), library, inventory/assets, hostel, activities/cafeteria. Acceptance per slice: role-specific screens tested with real operators; sensitive records audited; retention applied.

**Phase 09 Learning and public presence.** Deliver: courses, assignments, online tests with server-side timing, school website, alumni, helpdesk. Acceptance: answer keys never reach the browser; public pages never leak tenant data through caches.

**Phase 10 Analytics, workflow, integrations, AI.** Deliver: read models, report builder over a semantic layer, workflow designer, public API with scopes, webhooks, AI assistance with per-user permission filtering and evaluation sets. Acceptance: report builder and AI cannot return data a user could not see on screen; red-team tests pass.

**Phase 11 Hardening and launch.** Deliver: load tests at target concurrency, penetration test remediation, restore drills including single-school restore, DR plan, support tooling, onboarding playbook, pilot success criteria met. Acceptance: go-live checklist complete.

---

## 4. Audit prompts (run at every phase end and before every release)

### Tenant and branch isolation audit
```
Audit tenant and branch isolation across the codebase and database. Check: every school-owned table has school_id first in its PK,
composite foreign keys, forced RLS and the branch policy where campus_id exists; the application role cannot bypass RLS; context is set
per transaction; every raw SQL, ExecuteUpdate/ExecuteDelete, IgnoreQueryFilters, background job, cache key, file path, SignalR group,
search query, export, report and AI retrieval carries school (and branch where applicable). Write failing tests for any gap, fix, and report.
Output: findings table (severity, location, evidence, fix, test).
```

### Authorisation audit
```
Audit authorisation. Check: every endpoint declares a catalogue permission; no UI-only checks; list endpoints filter in SQL;
section/children/self scopes enforced; policies cover locks, closed periods, maker-checker and thresholds; users cannot escalate or widen
their own scope; sensitive permissions require step-up and audit; masking applies in exports, search, reports and AI; caches invalidate on
permissions_version change. Generate the role-by-endpoint expected matrix from the catalogue and templates and compare with actual behaviour.
Output: mismatches, missing tests, fixes.
```

### Security review
```
Perform a security review against OWASP ASVS-style categories: authentication, sessions and tokens, access control, input validation,
output encoding, file upload, secrets, cryptography, API abuse and rate limiting, webhooks (signature, replay, SSRF), dependency and
container scanning, logging of sensitive data, error handling, headers/CORS/CSP, and mobile/PWA storage. Cross-check the threat model.
Produce findings with severity and proofs of concept as tests; fix critical and high items.
```

### Money and calculation audit (Phases 04, 05, 07)
```
Review all calculations (grades, fees, late fees, concessions, allocations, journals, payroll). Verify decimal usage, rounding policy,
idempotency, immutability of issued/posted records, reversal paths, period locks, maker-checker, and reconciliation reports.
Build property tests and golden tests from supplied real sheets. Report any difference between screen, PDF and export values.
```

### Performance and scale review
```
Create k6 scenarios for: morning attendance, result publication, fee deadline payments and notifications, mass messaging, timed online test,
report generation. Run with realistic data volumes. Capture p50/p95/p99, error rates, database load, queue lag, cache hit rates.
Identify slow queries (EXPLAIN ANALYZE), missing indexes, N+1 patterns, lock contention (number sequences), connection pool limits.
Propose and implement fixes; re-run; report before/after.
```

### Privacy, compliance and accessibility review
```
Review against docs: consent, retention, deletion/export tooling, audit of sensitive reads, child-safeguarding rules in messaging and health records,
alignment with the draft Pakistani data protection principles, and published privacy notice requirements. Check WCAG 2.2 AA, Urdu/RTL rendering,
low-bandwidth behaviour, and offline attendance on low-end Android devices. Produce a gap list with owners.
```

### Resilience and recovery drill
```
Run and document: full database restore, single-school restore (rows filtered by school_id, foreign keys respected), queue outage,
cache loss, SMS/WhatsApp/payment provider outage with failover, duplicate delivery. Record timings against recovery objectives and
update runbooks.
```

---

## 5. Supporting artifact prompts (run when needed)

**OpenAPI and contracts.** "Generate and maintain the OpenAPI document from the code; add contract tests that fail on breaking changes; generate the TypeScript client; document error codes, pagination, idempotency and rate limits."

**Infrastructure as code.** "Write infrastructure as code for network, managed PostgreSQL with point-in-time recovery, Redis, object storage, container service, secrets vault, monitoring and alerting, for dev, staging and production; include a least-privilege role model and a cost estimate. Do not apply to any real account without human approval."

**CI/CD.** "Create pipelines: build, analyzers, unit/integration (Testcontainers), architecture, isolation, frontend tests, dependency/secret/container scans, container build, migration validation, staged deployment with smoke tests, manual production approval, rollback steps."

**Data migration and onboarding kit.** "Create import templates (English/Urdu), a data cleaning checklist, a migration runbook for moving a school from Excel or paper registers, validation reports, a go-live checklist and a hypercare plan."

**User documentation.** "Write role-based guides (principal, teacher, accountant, cashier, parent), FAQs and short task walkthroughs in English and Urdu; keep screenshots as placeholders; align terminology with the UI strings."

**Runbooks and support tooling.** "Write runbooks for incidents (payment failures, message failures, slow database, queue backlog, suspected data exposure), severity levels, communication templates, and specify support tools (school search, safe impersonation with approval, job retry, unmatched payments)."

**Pricing and licensing model.** "Propose plan tiers, limits, metering and invoicing rules consistent with the entitlement model; list tax and legal questions for an accountant and lawyer."

---

## 6. Gate checklist (use at the end of every phase)

- [ ] All stories accepted by the product owner on staging.
- [ ] Isolation, branch, permission and policy suites green in CI as the real application role.
- [ ] Money and calculation audits passed where relevant.
- [ ] Threat model and data classification updated.
- [ ] Performance targets met or risks accepted in writing.
- [ ] Documentation, API reference, runbooks and user guides updated (English/Urdu).
- [ ] Pilot school feedback collected and triaged.
- [ ] Backlog and roadmap re-estimated.

## 7. Pitfalls when using AI to build

- Asking for "the whole system" in one prompt. Work in slices and review each.
- Letting the assistant invent payment, SMS or WhatsApp interfaces or statutory rates. Always verify against official documentation and make values configurable.
- Accepting code without running tests. Require reported command output.
- Loosening a failing isolation or permission test instead of fixing the cause.
- Letting documents drift from code. Keep ADRs, progress notes and the traceability table current.
- Skipping human review of schema, authorisation, money and children's-data decisions.
- Using chat history as memory. Write decisions and progress into the repository.
