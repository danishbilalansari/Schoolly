# Multiple Schools, Each With Multiple Branches

## 1. The model

| Level | What it is | Isolation |
| --- | --- | --- |
| Organization (optional) | A group that owns several schools | Platform grouping only; no data sharing by default |
| **School** | The tenant. Identified by `school_id` | **Hard wall.** Row-level security; no school sees another's data |
| **Branch (campus)** | A physical location of one school. `app.campuses`, identified by `campus_id` | **Scope inside the school.** Users see only their branches |
| Academic year → class → section | Structure inside a branch (sections belong to one branch) | Inherits branch scope |

"Branch" and "campus" mean the same thing in the schema and code (`campus_id`).

Two separate controls keep this safe:

1. **School wall:** `school_id` and the `school_isolation` policy. Unchanged and mandatory.
2. **Branch scope:** `campus_id` and the restrictive `branch_scope` policy. A user restricted to North branch cannot read, change or create South branch rows, even through a bug in the API.

Rows with `campus_id IS NULL` are school-wide (for example an announcement to all branches, or a head-office journal entry).

## 2. What each branch can have

- Its own profile, address, contacts, principal, status and opening date; one main branch per school.
- Its own rooms, sections, students, staff, timetable and period structure.
- Its own fee plans (or school-wide plans), invoices, receipts and cash counters.
- Its own numbering (for example `NRT-2026-0001`), settings and holidays, falling back to school defaults.
- Its own vehicles, hostels, library copies, stores and assets.
- Its own reports and dashboards, plus school-wide consolidated reports for owners.

## 3. Who sees what

| User | Access |
| --- | --- |
| School owner, group director | All branches (`all_campuses = true`) |
| Branch principal, branch administrator | Their assigned branches |
| Teacher | Assigned sections (a subset of their branch scope) |
| Staff working at several branches | Branch list in `user_campus_access`; assignments over time in `staff_campus_assignments` |
| Parent | Linked children, wherever those children study (a family may have children at different branches) |
| Platform staff | Never through the school path |

Permissions decide **what** a person can do; scope decides **where**. Both are checked.

## 4. How the database enforces it

Every request transaction sets three values:

```sql
SELECT set_config('app.school_id',    '<school uuid>', true),
       set_config('app.user_id',      '<user uuid>',   true),
       set_config('app.campus_scope', 'all' /* or 'uuid1,uuid2' */, true);
```

- `all` means every branch of that school. A list restricts to those branches. A missing value hides all branch rows (fail closed).
- Scope comes from the server: `school_memberships.all_campuses` plus `user_campus_access`, never from the client. Cache it per user and school with tenant-prefixed keys, and refresh it on change.
- Tables carrying `campus_id`: students, staff, sections, enrollments, applications, enquiries, attendance (student and staff), marks, report cards, timetables, exams, fee plans, invoices, payments, refunds, expenses, journal entries, budgets, events, announcements, vehicles, hostels, library copies, assets, stores, visitors, gate passes, incidents, clinic visits and more (49 tables in the script).
- Consistency guards:
  - An enrolment's branch must equal its section's branch (composite foreign key).
  - Attendance, marks and report cards copy their branch from the enrolment through a trigger, so they cannot disagree.
  - Only one main branch per school.
- Branch reporting views (`v_branch_billing`, `v_branch_collections`, `v_branch_attendance`, `v_branch_enrolment`) use `security_invoker`, so scope applies to them too.
- `user_roles` and `user_campus_access` are exempt from branch scope so the API can calculate scope; changing them needs a high-level permission and is audited. `all_campuses` can be changed only by the account service role.

Tested on PostgreSQL 16: no scope returns nothing; a North user sees only North; creating or changing a South row is blocked; school-wide scope sees all branches of that school only; School B never sees School A's branches, even if given their IDs; an enrolment pointing to a section in another branch is rejected.

## 5. Branch lifecycle and movement

- **Open a branch:** create it, assign a principal, set rooms, periods, fee plans, numbering and users.
- **Close a branch:** block new admissions, transfer or graduate students, move staff and assets, close cash counters, lock accounting, then mark `closed`. Never delete.
- **Student transfer between branches:** `student_campus_transfers` (request → approval → effective date). On approval, create a new enrolment in the destination section; history stays. Pending dues move with a clear policy.
- **Staff at several branches:** `staff_campus_assignments` with dates; timetable and payroll use the assignment in force.
- **Family with children in different branches:** one guardian record per school; the parent portal shows all linked children; family challans can combine branches if the school enables it.

## 6. Money and accounting across branches

- Each invoice and payment carries its branch, so collections reconcile per branch and per cashier.
- Chart of accounts is shared per school; use `campus_id` on journal entries as a cost centre, with NULL for head office.
- Consolidated statements for owners sum all branches; branch accountants see only their branch.
- Inter-branch charges (shared services, transfers of funds) are explicit journal entries between branch cost centres.
- Payroll runs can be school-wide with a per-branch breakdown (payslips carry the branch).

## 7. Reports

- Branch dashboards (enrolment, attendance, collections, dues, staff).
- School-wide comparison across branches for owners and directors.
- Filters everywhere: all branches, one branch, several branches.
- Group reports across schools are only for group roles that each school has agreed to, aggregated, via a separate audited path.

## 8. Testing checklist

1. A user scoped to Branch 1 cannot read, update, delete or create Branch 2 records (every table with `campus_id`).
2. Missing or malformed scope returns nothing.
3. School-wide user sees every branch of their own school and none of another school.
4. Branch managers cannot grant themselves wider scope.
5. Cross-branch references (student to section, invoice to student, route to vehicle) are rejected or consistent.
6. Branch transfers preserve history and balances.
7. Reports, exports, cache keys, files and notifications respect branch scope.
8. Parents with children in different branches see all their children and nothing else.
