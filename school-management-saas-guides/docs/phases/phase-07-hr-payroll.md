# Phase 07: Human Resources and Payroll

**Goal:** manage the staff lifecycle and pay people correctly and on time, with strong access control over salary data.
**Effort:** 6–8 weeks. **Feature IDs:** HRM-01..13, PAY-01..11, ATT-09 (integration), ACC-02 (payroll journals).
**Prerequisites:** Phases 01 to 05. The `staff` table exists from earlier phases; this phase deepens it.

## 1. Objectives

- Complete staff records and documents, recruitment and onboarding.
- Leave, rosters and performance management.
- Payroll with statutory rules configured per school, approvals and accounting integration.

## 2. Data model

From the schema: `staff`, `staff_documents`, `job_openings`, `job_applicants`, `appraisals`, `trainings`, `salary_components`, `salary_structures`, `salary_structure_items`, `payroll_runs`, `payslips`, `payslip_lines`, `staff_loans`, `leave_types`, `leave_requests`, `leave_balances`, `staff_attendance`, `departments`.

Add: contracts, employment history, interview records, onboarding checklists, shifts and rosters, grievance and disciplinary cases, tax profiles, statutory registration details, payroll input adjustments, bank details (encrypted), settlement records.

## 3. Backend guidelines

### HR
- Staff and user accounts are distinct: a staff record may exist without a login; a login links via `user_id`.
- Effective dating for designation, department, campus and salary changes; never overwrite history.
- Document expiry job generates alerts (contracts, certifications, police verification, visas where relevant).
- Leave: policy engine for accrual, carry-forward, caps and blackout periods; approvals via the approval engine; balances updated by events; leave on days with scheduled classes triggers substitution suggestions (Phase 03).
- Recruitment: public careers page optional; applicant data is personal data; define retention and anonymise rejected applicants after the retention period.
- Onboarding checklist templates by role; tasks assigned to HR, IT and the manager.
- Exit workflow with clearance across library, inventory, finance and IT; final settlement calculation.

### Payroll (treat as high-risk, pure-function core)
- Components: earnings, allowances, deductions, employer contributions, each with taxable and statutory flags.
- Calculation inputs: salary structure effective on the period, attendance and leave, overtime, loans, adjustments.
- Rule sets for income tax withholding, EOBI and provincial social security are data, not code: versioned, dated, editable by authorised users, with the current statutory tables loaded by your team and verified by an accountant for each tax year. Do not hard-code rates.
- Pro-rata for joiners and leavers; arrears and increments with back-dated effective dates.
- Run lifecycle: draft → calculated → reviewed → approved → posted → paid → locked. One run per month per school (constraint exists); reopen only with privileged approval and an audit entry.
- Variance report against the previous month highlights large changes before approval.
- Maker-checker: the preparer cannot approve.
- Output: payslips as PDFs delivered securely, bank transfer files for the school's banks, journal entries to accounting, statutory returns data exports.
- Loans: schedule, deductions per run, early settlement.

### Security
- Salary, bank and tax data need separate permissions, encryption of sensitive fields and a view audit.
- Payslips downloadable only by the employee and authorised payroll staff.
- Mask salaries in lists by default.

## 4. Frontend guidelines

- Staff directory and 360° profile with tabs; organization chart.
- Recruitment board with stages, interview scheduling and scorecards.
- Leave calendar showing team availability; leave balance on the employee's home.
- Payroll workspace: input checks, variance, line-by-line drill-down, approve, post and download bank file; clear status banners.
- Employee self-service: profile updates (with approval), payslips, leave, attendance, documents.
- Roster builder with coverage warnings.

## 5. Pakistan notes

- Statutory deductions and contributions (income tax withholding on salary, EOBI, provincial social security) and filing practices change; keep them configurable and reviewed by an accountant each year.
- Many schools pay part of salaries in cash or by bank transfer in batches; support both and record payment evidence.
- Teachers' contracts may be per-term or per-session; support non-monthly and part-time structures, and honoraria for visiting faculty.
- Overtime and extra-class payments are common; model them as configurable components.

## 6. Testing

- Property and golden tests: payroll for representative scenarios reviewed by an accountant (joiner, leaver, unpaid leave, overtime, loan, arrears, mid-month increment).
- Integration: leave accrual, run lifecycle, reopen, posting to ledger.
- Isolation: salary and HR data per school; staff can only view own payslips; payroll staff cannot see other schools' data.
- Access tests: users without the salary permission see no amounts anywhere (APIs, exports, reports, search).

## 7. Deliverables and definition of done

- [ ] HR records and workflows complete for pilot school.
- [ ] Payroll run reproduces the school's manual calculation for two months.
- [ ] Payslips, bank file and journal outputs verified.
- [ ] Salary data access controlled and audited.
- [ ] Isolation suite green.

## 8. Pitfalls

- Hard-coding tax and contribution rates.
- Allowing history to be overwritten by salary edits.
- Showing salaries in general search results or exports.
- Letting one person prepare and approve payroll.

## 10. Multi-branch requirements (added)

- Staff have a primary branch and dated assignments to other branches (BRN-08); timetable, attendance and payroll use the assignment in force.
- Branch HR users see only staff of their branches; school HR sees all.
- Payroll runs are school-wide with per-branch breakdown and cost-centre postings; payslips carry the branch.
- Transfers between branches are recorded with effective dates and approvals.
