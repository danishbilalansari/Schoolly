# Phase 10: Analytics, Workflow, Integrations and AI

**Goal:** give leaders insight, give schools configurable workflows and a public API, and add AI assistance safely.
**Effort:** 6–8 weeks. **Feature IDs:** RPT-03..08, WFL-01..06, INT-01..08, AI-01..07, PLT-10.
**Prerequisites:** Phases 01 to 09 (enough data and modules to analyse).

## 1. Objectives

- A report builder and scheduled reports that respect permissions.
- Configurable approval workflows across modules.
- A documented public API, webhooks and device integrations.
- Optional AI features with tenant isolation and human oversight.

## 2. Data model

From the schema: `approval_requests`, `approval_steps`, `api_clients`, `webhooks`, `outbox_events`, `import_jobs`, `notifications`.

Add: saved reports and schedules, report snapshots, dashboard definitions, workflow definitions and versions, API usage logs, webhook delivery log, usage meters per school, AI conversations, AI usage and cost logs, embeddings tables (tenant-scoped), prompt and template versions.

## 3. Backend guidelines

### Analytics and reporting
- Separate read models: summary tables and materialized views refreshed by jobs, so dashboards do not scan transactional tables. Always include `school_id` in these tables and enable row-level security on them too.
- Consider a read replica for heavy reports. Make sure replicas apply the same roles and policies.
- Report builder: a whitelisted semantic layer (entities, fields, joins, filters) rather than free SQL. Every generated query runs in the tenant transaction. Apply field-level permissions (for example salary).
- Large reports are background jobs producing files with expiring signed links and audit entries.
- Group analytics for organizations: only for explicitly authorised group roles through a separate, audited path; school data is aggregated, not exposed row by row, unless each school consents.
- Risk indicators (attendance drop, fee default, academic decline) are transparent rules first; any predictive model is optional, explainable and reviewed by staff before action.

### Workflow engine
- Definitions are data: steps, approver rules (role, manager, specific person), conditions (amount thresholds), timeouts and escalation.
- Domain modules call workflows through contracts and react to events; no module embeds approval logic.
- Version definitions; running instances keep their version.
- Delegation and out-of-office handling; full history and audit.

### Public API and integrations
- API clients per school: key or OAuth client credentials, scopes per module and action, rate limits, IP allow-lists optional, key rotation, last-used tracking.
- Versioned, documented, with sandbox data; contract tests protect compatibility.
- Webhooks: signed payloads, retries with backoff, dead-letter, replay tool, per-school secrets in the vault.
- Device integrations (biometric, RFID, GPS): documented ingestion contracts; adapter services per vendor.
- Payment, messaging and accounting integrations behind provider interfaces with sandbox tests.
- Standards support (OneRoster, LTI) only when a customer needs them.
- Usage metering feeds plan limits and billing.

### AI features
- **Isolation:** retrieval always filtered by `school_id` and the asker's permissions; embeddings and vector indexes are tenant-scoped; no shared conversation memory across schools or users.
- **Data minimisation:** send the least personal data necessary; pseudonymise where possible; never send secrets or national ID numbers; contract with providers that prohibit training on your customers' data; keep a record of what data classes each feature uses.
- **Human oversight:** AI drafts text, quizzes and summaries; humans approve. AI never decides on admission, discipline, expulsion, grading finality, payroll or termination.
- **Safety:** prompt-injection defences (treat retrieved content as data, strip instructions, restrict tools), output filtering, rate limits and abuse monitoring.
- **Controls:** per-school on/off switch, usage logs, cost budgets, model and prompt versioning, evaluation sets for quality and regression, and clear labelling of AI-generated content.
- **Children:** no direct open-ended AI chat for young students unless the school opts in with appropriate safeguards.

## 4. Frontend guidelines

- Dashboard builder with drag-and-drop tiles and role defaults.
- Report builder UI: field picker, filters, preview, save, schedule, share.
- Workflow designer: visual step editor with validation (no dead ends, no unreachable steps).
- Developer portal: keys, scopes, usage, webhook log, documentation.
- AI surfaces: clearly marked assistant panel, "review and apply" flows, source citations to school records the user may access.
- Accessible charts with data table alternatives; Urdu-friendly formatting of numbers and dates.

## 5. Security and privacy

- Report exports are a main leak path: permission checks, row-level security, watermarking for sensitive reports and audit.
- API keys hashed at rest; shown once; scoped narrowly.
- Webhook endpoints validated to prevent server-side request forgery (block internal addresses).
- Run a privacy impact assessment for each AI feature.

## 6. Pakistan notes

- Regulatory and board reports vary by province; keep templates configurable.
- Dashboards should work on laptops and phones in low-bandwidth conditions; prefer pre-computed summaries.
- With no enacted data protection law yet, follow the draft's principles and your own published AI-use policy; offer schools a clear opt-in.

## 7. Testing

- Unit: workflow condition evaluation, rate limiting, report query generation.
- Integration: scheduled report generation, webhook retry, API scope enforcement, workflow versioning.
- Isolation: report builder cannot reach another school's data even with crafted filters; API key for School A cannot touch School B; AI retrieval returns only the asker's permitted records (red-team tests with injected instructions).
- Performance: dashboard load on the largest pilot school; concurrent report generation.
- AI evaluation: regression sets for draft quality, factuality against school data, refusal behaviour.

## 8. Deliverables and definition of done

- [ ] Report builder and scheduling live with permission-aware fields.
- [ ] Workflow engine used by at least three modules.
- [ ] Public API, sandbox and developer portal published.
- [ ] AI features behind per-school switches with logs and evaluations.
- [ ] Isolation and red-team test suites green.

## 9. Pitfalls

- Giving the report builder raw SQL.
- AI retrieval without per-user permission filters.
- Using the same vector index for all schools without enforced filters.
- Webhooks that can be pointed at internal services.

## 10. Multi-branch requirements (added)

- Branch dashboards and school-wide comparison reports (BRN-14); every report has a branch filter that is intersected with the user's scope.
- Report builder and AI retrieval apply branch scope exactly like permissions (a branch user's question cannot return another branch's data).
- Workflows support branch-specific approvers (branch principal, branch accountant) with escalation to school-level roles.
- API clients can be limited to selected branches; webhooks include the branch in payloads.
