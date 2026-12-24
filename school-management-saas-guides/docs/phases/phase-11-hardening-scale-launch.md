# Phase 11: Hardening, Scale and Launch

**Goal:** prove the platform is secure, fast, recoverable and supportable, then launch deliberately.
**Effort:** 4–6 weeks, then ongoing. **Feature IDs:** SEC-01..12, PLT-08, PLT-14, PLT-15.
Run a smaller version of this phase before the first pilot, and the full version before general availability.

## 1. Objectives

- Meet agreed performance, reliability and security targets.
- Rehearse failure and recovery, including per-school restore.
- Complete legal, operational and support readiness.
- Roll out in controlled waves.

## 2. Targets (set numbers with your team; these are starting points)

| Area | Starting target |
| --- | --- |
| Availability | 99.9% monthly for core services |
| Latency | 95% of common requests under 500 ms at the API |
| Peak load | Test at 30,000 concurrent users, then adjust to measured growth |
| Recovery | Data loss at most 15 minutes; restore within 4 hours |
| Jobs | Emergency messages start within one minute; bulk jobs finish in agreed windows |

## 3. Performance and scale

- Load-test the real peaks: morning attendance, result publication, fee deadline day, mass notifications, timed online tests.
- Tools: k6 or similar, with realistic data volumes (hundreds of schools, hundreds of thousands of users, millions of attendance and ledger rows).
- Find and fix: missing indexes (always lead with `school_id`), N+1 queries, large payloads, lock contention on number sequences, connection pool exhaustion, slow reports.
- Connection management: pooled connections sized to database capacity; use a pooler in front of PostgreSQL only if it keeps transaction-scoped settings correct (transaction pooling is compatible with `set_config(..., true)`; session pooling needs extra care). Test this explicitly.
- Fairness: per-school rate limits, job queue fairness, and quotas so one school cannot starve the others.
- Caching strategy reviewed: tenant-prefixed keys, short lifetimes for permission data, explicit invalidation.
- Read replicas for reports; verify roles and row-level security on replicas.
- Archive or partition large tables by date (attendance, audit, GPS, messages) with retention jobs.
- Autoscaling rules tested; cold-start behaviour measured.
- Frontend budgets: bundle sizes, time to interactive on low-end phones over slow networks.

## 4. Security hardening

- Independent penetration test (web, API, mobile, cloud configuration) and fix tracking.
- Tenant isolation audit: review every query path, every raw SQL use, every `IgnoreQueryFilters`, every background job and every cache key; extend automated tests until they cover all of them.
- Verify the application role cannot bypass row-level security in staging and production; run a scripted check at every deployment.
- Secrets rotation drill, key management review, dependency and container scanning.
- Web application firewall, rate limits, bot protection on public forms.
- Review file upload paths, signed link lifetimes and malware scanning.
- Threat model refreshed; abuse cases (credential stuffing, enumeration, scraping children's data, SMS fraud) tested.
- Security headers, CORS, CSP and cookie settings verified.

## 5. Reliability and recovery

- Backups: automated, encrypted, off-site; point-in-time recovery enabled.
- **Restore drills:** full database restore; single-school restore into a scratch database followed by a controlled merge or export (rows filtered by `school_id`, foreign keys respected); record the runbook and timings.
- Failure drills: database failover, queue outage, cache loss, provider outage (SMS, WhatsApp, payment), region-level disruption if multi-region is planned.
- Idempotency and duplicate-delivery tests under failure.
- Disaster recovery plan with roles, contacts and communication templates.
- Chaos exercises in staging; game days with support staff.

## 6. Privacy and compliance readiness

- Data inventory, retention schedule, consent flows, access and correction process, deletion and export tooling (PLT-14).
- Child-data safeguards reviewed with counsel; staff access rules documented.
- Published privacy notice and terms; data processing agreements for schools.
- Breach response playbook with notification templates and decision tree.
- Monitor the status of Pakistan's proposed data protection law and any sector rules; keep a compliance backlog.
- Confirm tax and invoicing obligations for your subscription revenue with an accountant.

## 7. Operations and support

- On-call rota, runbooks, incident severity levels, status page and customer communication process.
- Dashboards and alerts reviewed for noise and coverage (error budgets, queue depth, payment notification failures, message failures, slow queries, per-school usage anomalies).
- Support tooling: school search, safe impersonation with approval and logs, job retry tools, payment unmatched queue, message delivery lookup.
- Customer onboarding playbook: data migration checklist, training sessions in English and Urdu, go-live checklist, hypercare period.
- Documentation: user guides per role, video walk-throughs, FAQ, release notes.
- Usage and billing meters verified; invoices for schools generated correctly.

## 8. Launch plan

1. **Private pilot (2–3 schools, different sizes and provinces):** weekly feedback, daily monitoring, rapid fixes, success criteria defined in advance (attendance within 2 minutes per class, fee reconciliation accuracy, parent adoption).
2. **Limited release (10–20 schools):** onboarding playbook refined; support staffing validated.
3. **General availability:** self-service signup optional; marketing and partner channels; capacity plan updated.
4. **Post-launch:** quarterly security and performance reviews, annual restore and penetration tests, roadmap review from usage data.

Use feature flags per school and keep a quick rollback path for every release.

## 9. Go-live checklist

- [ ] Load tests pass at target concurrency with room to spare.
- [ ] Penetration test findings closed or accepted with owners.
- [ ] Isolation test suite green; production role verified not to bypass row-level security.
- [ ] Backup, restore and per-school restore rehearsed within targets.
- [ ] Monitoring, alerts and on-call in place.
- [ ] Payment, SMS and WhatsApp providers in production mode with failover tested.
- [ ] Legal documents, privacy notice and processing terms published.
- [ ] Support, training and onboarding materials ready in English and Urdu.
- [ ] Pilot success criteria met; sign-off from pilot school leaders.

## 10. Pitfalls

- Launching without a rehearsed restore, especially per-school restore.
- Testing performance with tiny data sets.
- Treating the first pilot as a demo rather than the source of requirements.
- Ignoring support tooling until customers complain.

## 11. Multi-branch requirements (added)

- Extend the isolation audit to branch scope: every query path, report, export, cache key and job must be tested with a branch-restricted user.
- Performance tests include schools with 5 to 20 branches and large branches; confirm the branch policy keeps plans efficient (indexes lead with `school_id`, then `campus_id`).
- Rehearse branch closure (BRN-15) and a single-branch export.
- Launch with at least one multi-branch pilot school.
