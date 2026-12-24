# Roles, Permissions and Policies

How access is controlled for many schools, many branches and many kinds of users.

## 1. The short answer

Yes, it can and should be policy-based. The best design is a **layered, deny-by-default model**:

| Layer | Question it answers | Where it lives |
| --- | --- | --- |
| 1. Tenant and entitlement | Is this person an active member of this school, is the school active, and does its plan include this module? | Token, membership, subscription, database row-level security |
| 2. Permission (role-based) | Is the person allowed to perform this kind of action? | `platform.permissions`, `app.roles`, `app.role_permissions`, `app.user_roles` |
| 3. Scope | On whose data? Whole school, their branches, their sections, their children, only themselves | Scope in the grant, branch scope in the database, relationships (assignments, guardian links) |
| 4. Policy (rule-based) | Under what conditions? State, time, amount, ownership, relationship, separation of duties | `app.access_policies` (data-driven rules) plus a few coded handlers |
| 5. Exceptions | Temporary or individual changes | `app.permission_overrides`, `app.delegations`, approved support access |
| 6. Obligations | What must happen if allowed? | Audit, require a reason, require recent second-factor check, mask fields |

**Decision rule:** nothing is allowed unless layers 1 to 3 allow it; any matching deny in layers 4 or 5 wins; obligations are applied to allowed requests.

This is role-based access control (RBAC) for the coarse structure, with attribute and relationship rules on top. Pure RBAC cannot express "a teacher may enter marks only for their own section, only until the paper is locked, and never for a section in another branch". The layers above can.

## 2. Vocabulary

- **Subject:** the signed-in user, in one school, with their roles, branches, assignments and session facts (such as last second-factor check).
- **Permission:** an action name, `module.resource.action` (for example `exams.marks.enter`).
- **Resource:** the record being touched (a student, a paper, an invoice).
- **Scope:** how far a grant reaches: `school`, `branch`, `section`, `children`, `self`.
- **Policy:** a rule that adds conditions or obligations to permissions.
- **Role:** a named bundle of permission-and-scope pairs.

## 3. The permission catalogue

- `docs/permissions-catalogue.csv` lists **223 permissions** across 23 modules; the same data is seeded by `database/seed_access_control.sql` into `platform.permissions`.
- Naming: lowercase `module.resource.action`. Actions are verbs: `view`, `create`, `update`, `manage`, `approve`, `publish`, `reverse`, `lock`, `export`.
- Each permission carries flags:
  - `is_sensitive`: audited on use, hidden from general roles (salary, identity numbers, health, counselling, safeguarding, journal posting, period close).
  - `requires_step_up`: needs a recent second-factor check (for example refund approval, payroll approval, role changes).
  - `is_delegable`: may be given temporarily to someone else.
  - `allowed_scopes`: which scopes make sense (`admin.*` only school or branch).
- Generate C# constants and a TypeScript union from the catalogue so code and database never drift. Adding a feature means adding its permission first, in the same pull request.
- Only the platform team edits the catalogue. Schools choose which roles get which permissions; they never invent permission names.

## 4. Scopes

Order of reach: `school` ⊃ `branch` ⊃ `section` ⊃ `self`. `children` is a separate relationship scope for guardians.

| Scope | Meaning | How the server computes it |
| --- | --- | --- |
| `school` | Everything in the school, all branches | `school_memberships.all_campuses = true` |
| `branch` | Records in the user's branches | `user_campus_access` (or all branches) → `app.campus_scope` |
| `section` | Sections the user teaches or leads | `teacher_assignments` and class-teacher links, active for the year (plus approved substitutions) |
| `children` | Students linked to the guardian with portal access and no custody block | `student_guardians` |
| `self` | The user's own record | The user's own student, staff or guardian row |

A grant is a pair: `students.profile.view` at `section` means "view students, but only in my sections". Role assignments can be limited to specific branches (`user_roles.campus_id`) and dated (`starts_at`, `expires_at`).

The database enforces the school wall and the branch scope even if application code has a bug. Section, children and self scopes are enforced in the application through query specifications (section 9), and tested heavily.

## 5. Roles

### Platform role templates
- 27 templates are seeded in `platform.role_templates`, with 1,101 permission grants (see `docs/ROLE-MATRIX.md` for the matrix).
- Staff: school owner, school administrator, branch administrator, principal, vice principal, academic coordinator, teacher, class teacher, examination officer, admissions officer, accountant, finance manager, cashier, HR manager, HR officer, librarian, transport manager, hostel manager, inventory manager, school nurse, counsellor, safeguarding lead, receptionist, security officer, IT administrator.
- Family: parent or guardian, student.
- Platform staff (super admin, support, billing) are separate and use a different pipeline; their permissions never appear in school roles.

### Provisioning
When a school is created, call `app.provision_access()` inside the school's context. It copies templates into the school's own `roles` and `role_permissions` and copies default policies into `access_policies`. It is safe to run again. After that the school owns its copy.

### Customising roles (rules the API must enforce)
1. System roles can be copied and renamed; edits to a copy never change the template. Offer "reset to template".
2. **No privilege escalation:** a person can grant only permissions they hold, at a scope no wider than their own.
3. A school can never grant a permission its plan does not include, or any platform permission.
4. Locked policies and a minimum set of system roles cannot be removed.
5. **Last-owner protection:** the last school owner cannot be demoted or removed.
6. Changing `admin.roles.manage`, `admin.users.manage` or any sensitive permission requires step-up verification and creates an audit entry.
7. Warn on separation-of-duties conflicts when roles are edited or combined (`platform.sod_rules`).
8. Combining roles gives the union of permissions; deny overrides win over any union.

### Who gets what, in principle
- **Teachers** get section scope on students, attendance and marks; no money, salary or other branches.
- **Cashiers** can collect and view payments in their branch, but cannot reverse or refund.
- **Accountants** prepare; **finance managers** approve and close periods.
- **HR officers** manage records; only **HR managers** see salary; payroll **preparation** and **approval** belong to different people.
- **Counsellors** and **safeguarding leads** alone hold counselling and safeguarding records.
- **IT administrators** manage accounts and integrations and cannot see student records.
- **Parents** see only their linked children; **students** see only themselves.

## 6. Policies (the policy-based layer)

### 6.1 What a policy is
A policy is data: a permission pattern, an effect, a priority and a condition.

```json
{
  "name": "Attendance edit window",
  "permission_pattern": "attendance.student.mark",
  "effect": "deny",
  "priority": 100,
  "condition": { "fact": "resource.age_hours", "op": ">", "param": "hours" },
  "parameters": { "hours": 24 }
}
```

- **Effects:** `deny`, `allow` (rare, for narrow exceptions), `require_approval`, `require_step_up`, `require_reason`.
- **Patterns:** exact (`fees.refunds.approve`), prefix (`accounting.journals.*`), or all (`*`).
- **Priority:** lower number runs first. Deny wins over allow regardless of order.
- **Locked** policies (safety and integrity rules) cannot be disabled by a school. **Tunable** ones expose parameters (hours, limits, thresholds) that a school administrator can change.

### 6.2 Conditions
A small JSON language, evaluated by a safe interpreter you write: `all`, `any`, `not`, and comparisons (`=`, `!=`, `>`, `<`, `in`) on named **facts**. **Never** accept free-form code or expressions from schools.

Facts the engine can supply:

| Group | Examples |
| --- | --- |
| subject | `subject.user_id`, `subject.audience` (staff or family), `subject.has_role`, `subject.branch_ids` |
| resource | `resource.status`, `resource.branch_id`, `resource.amount`, `resource.requested_by`, `resource.prepared_by`, `resource.paper_locked`, `resource.period_closed`, `resource.age_hours`, `resource.counsellor_id` |
| relationship | `relationship.custody_restricted`, `relationship.is_assigned_teacher` |
| action | `action.is_write` |
| school | `school.status`, `school.plan_modules` |
| session | `session.mfa_age_minutes`, `session.is_support_access` |
| permission | `permission.is_sensitive`, `permission.requires_step_up` |

Handlers load only the facts a matching policy needs.

### 6.3 The 15 default policies (seeded)

1. Attendance edit window (tunable): marking is allowed within hours; later changes need a correction request.
2. Locked marks: nobody enters marks for a locked paper.
3. Unpublished results hidden from families and students.
4. No self-approval: nobody approves a request they created.
5. Payroll maker-checker: the preparer cannot approve the run.
6. Large refunds need a second approver (tunable limit).
7. Large concessions need a second approver (tunable limit).
8. Closed accounting period blocks postings.
9. Closed period blocks payment reversal.
10. Suspended school is read-only.
11. Closed branch is read-only.
12. Custody restriction blocks guardian portal use and pickup.
13. Step-up verification for sensitive actions (tunable minutes).
14. Reason required to view sensitive records.
15. Counselling notes visible only to the counsellor on the case or the safeguarding lead.

### 6.4 When to use code instead of data
Use a coded handler when the rule needs joins or complex logic (teacher assigned to this paper's section, guardian link with portal access, substitution in force). Use data policies for thresholds, windows, states and approval requirements that schools may tune. Both run in the same pipeline and return the same kind of decision.

## 7. Separation of duties and maker-checker

- Record level (enforced): the same person cannot request and approve the same item, prepare and approve the same payroll run, or enter and verify the same marks where configured.
- Role level (advised): `platform.sod_rules` lists conflicting permission pairs (`block` or `warn`). The role editor and user assignment screens warn when one person would hold both. Owners and administrators hold broad roles by design; their record-level protection comes from the policies above.
- Approval engine: `require_approval` creates a request through the Phase 01 workflow engine instead of failing.

## 8. Exceptions

- **Overrides** (`permission_overrides`): allow or deny one permission for one person, with reason, optional expiry and the granter recorded. Deny overrides win. Review them regularly.
- **Delegation** (`delegations`): temporary transfer of a role or listed permissions, with start and end. Non-delegable permissions (all `admin.*`, payroll runs, period close, salary view and other sensitive ones) are refused. Delegates never gain more than the delegator holds.
- **Support access:** platform staff get time-limited, school-approved, logged access with a visible banner; `session.is_support_access` lets policies restrict it further (for example no exports).
- **Break-glass:** an emergency grant for a named permission set, with a mandatory reason, short expiry, immediate alert to owners and full audit.

## 9. Implementation in ASP.NET Core (.NET 9)

### 9.1 Building blocks
1. **Generated catalogue:** a `Permissions` static class and a TypeScript type, produced from the catalogue.
2. **Endpoint declaration:** every endpoint must declare a permission (or `[AllowAnonymous]` with a reason). An architecture test fails the build otherwise.
3. **`IAccessDecisionService`:** the single entry point. Input: subject, permission, optional resource and context. Output: allow or deny with a reason code, obligations and (for lists) a scope specification.
4. **Effective permissions provider:** resolves roles, branch assignments, delegations and overrides into a set of (permission, scope) pairs.
5. **Policy evaluator:** loads matching policies and evaluates conditions against facts.
6. **Resource handlers:** per entity, for relationship checks (section, guardian, ownership).
7. **Scope specifications:** turn the user's scope into query predicates.
8. **Obligation handlers:** step-up, reason capture, audit, masking.

### 9.2 Example: declaring and checking

```csharp
// Endpoint: declare the permission; the framework enforces it before the handler runs.
app.MapPost("/api/v1/exams/papers/{id}/marks", EnterMarks)
   .RequirePermission(Permissions.Exams.Marks.Enter);

// Handler: resource-level check on the loaded record.
public async Task<Result> EnterMarks(Guid paperId, MarksDto dto, IAccessDecisionService access, ...)
{
    var paper = await db.ExamPapers.FindAsync(paperId);          // school/branch RLS already applied
    var decision = await access.CheckAsync(Permissions.Exams.Marks.Enter, Resource.From(paper));
    if (!decision.Allowed) return Result.Forbidden(decision.ReasonCode);   // e.g. "marks_locked", "not_assigned"
    ...
}
```

### 9.3 Lists must filter in the query
Never load everything and filter in memory.

```csharp
public interface IScopeSpec<T> { IQueryable<T> Apply(IQueryable<T> q, AccessContext ctx); }

public sealed class StudentScope : IScopeSpec<Student>
{
    public IQueryable<Student> Apply(IQueryable<Student> q, AccessContext ctx) => ctx.Scope switch
    {
        Scope.School or Scope.Branch => q,                                   // branch limit already enforced by the database
        Scope.Section  => q.Where(s => ctx.SectionIds.Contains(s.CurrentSectionId)),
        Scope.Children => q.Where(s => ctx.LinkedStudentIds.Contains(s.Id)),
        Scope.Self     => q.Where(s => s.Id == ctx.OwnStudentId),
        _ => q.Where(_ => false)
    };
}
```

When a user holds several roles with different scopes for one permission, use the widest.

### 9.4 Per-request pipeline
1. Authenticate; resolve school and membership; check the membership's `permissions_version` against the token.
2. Load effective permissions and scope from cache.
3. Begin the transaction and set `app.school_id`, `app.user_id`, `app.campus_scope`.
4. Authorise the endpoint permission (fast, in memory).
5. In the handler, apply scope specs to queries and run resource and policy checks on writes.
6. Apply obligations and audit.

### 9.5 Caching and invalidation
- Cache the effective permission set per school and user with a key like `school:{schoolId}:user:{userId}:access:v{permissionsVersion}`.
- Any change to roles, grants, overrides, delegations, branch access or relevant assignments bumps `school_memberships.permissions_version` for affected users and publishes an event. Old cache keys simply stop being used.
- The access token carries the version it was issued with; a mismatch triggers a refresh, so changes apply within seconds instead of at token expiry.
- Keep policies cached per school with a version too.
- Time-based items (delegation end, role expiry) must be checked at evaluation time, not just cached.

### 9.6 Field-level and data masking
- Define sensitive fields per entity (national ID, salary, medical notes, contact numbers).
- Project DTOs through a masking step driven by permissions (`students.identity.view`, `hr.salary.view`). Return masked values by default.
- Apply the same masks to exports, search results, report builder fields and AI context.

### 9.7 Frontend
- `GET /api/v1/me/access` returns the user's permissions with scopes and the branches they can use.
- `useCan('exams.marks.enter')` and `<Can>` hide or disable UI. This is convenience only; the server decides.
- Show a friendly reason for denials (locked, outside window, needs second approver) using the reason code.
- Admin screens: role editor with a module-by-permission matrix and scope picker; user access screen showing roles, branches, overrides and delegations; **effective access viewer** ("what can this person do, and why"); **why denied** tool that replays a decision with its reason; periodic **access review** that asks owners to confirm each privileged user.

## 10. What the database guarantees

- School isolation and branch scope on every table (see `MULTI-BRANCH.md`).
- Roles, grants, overrides, delegations and policies are themselves school-isolated rows.
- Grants must reference real catalogue permissions and valid scopes; override effects and policy effects are checked.
- Schools can read the catalogue and templates but cannot change them.
- Only the account service can change `all_campuses`; the application can bump `permissions_version`.
- `provision_access()` creates a school's roles and default policies idempotently.

Everything finer than branch (section, children, self, state conditions) is application logic, so it needs the test strategy below.

## 11. Testing strategy

1. **Catalogue integrity:** every endpoint maps to a catalogue permission; every permission is used or explicitly reserved; generated constants match the database.
2. **Role golden tests:** assert key facts (teacher cannot see salary; cashier cannot approve refunds; IT admin cannot read students; family roles cannot reach staff data).
3. **Matrix tests:** for each role template and each endpoint, an expected allow or deny table generated from the catalogue and templates, reviewed by product owners.
4. **Scope tests:** teacher in Section A cannot read Section B; branch user cannot read another branch; parent cannot read another child; substitute teacher access begins and ends on time.
5. **Policy tests:** decision tables per policy (window edges, locked papers, thresholds, closed periods, custody blocks, self-approval).
6. **Escalation tests:** users cannot grant what they lack, widen their own scope, edit locked policies or remove the last owner.
7. **Invalidation tests:** revoke a role and confirm the next request fails.
8. **Isolation tests:** cross-school attempts for every access-control table.
9. **Performance tests:** authorisation overhead per request stays small; list queries use a single scoped query with no per-row checks.
10. **Fuzz and negative tests:** malformed policies, circular delegations, expired grants.

## 12. Best strategy and build order

**Recommended approach:** an in-process, policy-based authorisation layer inside the modular monolith, using the catalogue, roles, scopes, data-driven policies and coded relationship handlers described above.

Why not an external policy engine at the start (for example OPA, Cedar, OpenFGA or Casbin)? They are valuable when many services need one shared decision point or when relationship graphs become very large. For a modular monolith with a known catalogue, an in-process evaluator is simpler, faster, easier to test with your own database, and keeps tenant context and transactions in one place. Hide the evaluator behind `IAccessDecisionService` so you can swap it later without touching modules. Revisit if you split services, need cross-product policy sharing or find the relationship model outgrowing SQL.

Build order:
1. **Phase 01:** catalogue and constants; templates; `provision_access`; effective permission provider with cache and versioning; endpoint attribute with architecture test; role and assignment screens; audit; first policies (self-approval, suspended school).
2. **Phase 02–03:** scope specs for students, sections, attendance; relationship handlers (teacher assignment, guardian link); custody policy; attendance window.
3. **Phase 04–05:** exam and finance policies (locks, closed periods, thresholds), maker-checker, approvals, step-up.
4. **Phase 06:** family roles in portals; messaging rules.
5. **Phase 07–08:** salary masking, health and safeguarding rules, caseloads.
6. **Phase 10:** report builder and AI honouring the same decisions; access reviews.
7. **Phase 11:** access audit and penetration test of authorisation.

## 13. Worked examples

- **Teacher enters marks:** has `exams.marks.enter` at `section`; the paper's section must be one they teach; the paper must not be locked; the paper's branch must be in their branch scope (database); the action is audited.
- **Parent views results:** has `exams.results.view` at `children`; the child must be linked with portal access and no custody block; the result set must be published; only that child's rows return.
- **Cashier tries a refund:** lacks `fees.refunds.approve`; the UI hides it; the API returns forbidden with a reason code.
- **Finance manager approves a large refund:** has the permission; step-up policy asks for a fresh second factor; the amount exceeds the limit, so a second approver step is created; the requester cannot approve their own request.
- **Branch accountant views statements:** has `accounting.statements.view` at `branch`; the database limits rows to their branch; consolidated statements are not available to them.
- **HR officer opens a staff profile:** can view and edit the record but salary fields are masked because they lack `hr.salary.view`.
- **Class teacher's substitute:** receives a time-limited delegation of section scope; access ends automatically.

## 14. Pitfalls

- Checking permissions only in the UI.
- Letting roles contain scope ("branch teacher" roles) instead of using scope on grants and role assignments; roles multiply and become unmanageable.
- Evaluating policies per row in a list instead of filtering in the query.
- Allowing schools to invent permissions or free-form rules.
- Caching permissions without a version and then serving stale access.
- Giving owners and administrators exemptions from record-level rules such as self-approval.
- Forgetting masking in exports, search and AI.
- Skipping the access review and override clean-up, which turns exceptions into permanent privileges.
