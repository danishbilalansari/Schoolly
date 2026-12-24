# Phase 01: Platform, Tenancy and Identity

**Goal:** schools can be created and sign in; users have roles and scoped access; everything is audited; isolation is proven.
**Effort:** 6–8 weeks. **Feature IDs:** PLT-01..04, 06, 07, 09, 11, 12, 16, 18; IAM-01..06, 09..15; WFL basics; SEC-01, 02, 04, 06.
**Prerequisite:** Phase 00 complete.

## 1. Objectives

- A platform console to create and manage schools and plans.
- Secure sign-in with multiple school memberships and a school switcher.
- Role and permission management with data scopes.
- Audit trail and the first approval workflow engine.
- A passing, automated isolation test suite covering every table that exists.

## 2. Data model

From the schema: `platform.schools`, `platform.users`, `platform.refresh_tokens`, `platform.plans`, `platform.subscriptions`, `platform.organizations`, `app.school_memberships`, `app.roles`, `app.role_permissions`, `app.user_roles`, `app.audit_logs`, `app.school_settings`, `app.approval_requests`, `app.approval_steps`, `app.notifications`, `app.files`.

Add before coding: platform staff accounts and their own roles (separate from school roles), feature flags per school, password and MFA tables, login attempts, invitation tokens, support-access grants.

## 3. Backend guidelines

> **Authorisation design:** follow `../ACCESS-CONTROL.md` (permission catalogue, scopes, data-driven policies, caching with `permissions_version`, tests). Run `database/seed_access_control.sql` and call `app.provision_access()` when provisioning each school. The notes below summarise; the guide is authoritative.

### Identity module
- Passwords: Argon2id or PBKDF2 via a proven library; never roll your own. Enforce length-based policy and breach-list checks.
- Access token lifetime 10–15 minutes; refresh token rotation with reuse detection (revoke the family on reuse); store refresh tokens hashed.
- Token claims: user ID, active school ID, membership role IDs, token version. Permissions are resolved server-side and cached with tenant-prefixed keys; do not put long permission lists in the token.
- School switch endpoint: verifies active membership, issues a new token for the chosen school. No endpoint accepts a school ID that the token does not already authorize.
- MFA: authenticator app and one-time codes by SMS or WhatsApp; mandatory for platform staff and school administrators.
- Invitation flow: administrator invites by email or phone; the invitee sets a password; membership is created by the `school_auth` role only.
- Account service uses the `school_auth` database role; the normal API never does.

### Authorization
- Permission model: `module.resource.action` strings (for example `students.profile.view`) stored in `role_permissions`.
- Scope model: school, campus, section, own children, own record. Implement scope as reusable query filters (for example "sections taught by this teacher") applied in handlers, with tests.
- Policy handlers combine permission and scope; deny by default.
- Provide system roles (administrator, principal, teacher, accountant, HR, librarian, parent, student) that schools can copy and customise.
- Sensitive actions (exports, role changes, salary view) require step-up confirmation.

### Tenancy
- Middleware order: authenticate → resolve school from token → verify membership still active → set `ITenantContext` → open transaction with `set_config`.
- Platform staff requests use a different pipeline, never the tenant pipeline.
- Provisioning a school (single transaction): school row, first administrator membership, default roles and permissions, default settings, number sequences, sample grading scale.
- Suspension: middleware returns read-only mode; writes return a clear error code.

### Audit
- Write audit entries from a save-changes interceptor and from explicit calls for reads of sensitive records.
- Record user, school, action, entity, entity ID, changed fields (before and after, with sensitive values masked), IP and correlation ID.
- `school_app` can insert but not update or delete audit rows (already enforced by grants).

### Approvals (basic engine)
- Generic request with ordered steps, approver by role or person, decisions, comments, delegation, expiry and escalation.
- Domain modules request approval through the `Contracts` interface and react to the outcome by event.

### Platform console API
- School list with filters, create, activate, suspend, reinstate, assign plan, set limits.
- Usage queries run through a separate, narrow database role with read-only access to aggregate views, never raw school tables.
- Platform actions audited in a platform-level audit table.

## 4. Frontend guidelines

- Sign-in, MFA, forgot password, accept invitation, school picker and switcher.
- Platform console (separate route tree and bundle): schools, plans, subscriptions, feature flags, usage, support access requests.
- School administration screens: users, roles and permission matrix, audit viewer, settings, branding.
- Permission context that hides unavailable navigation; server stays authoritative.
- Handle token refresh transparently with a single in-flight refresh; sign out on reuse errors.
- Session management page (devices, sign out everywhere).
- Accessible forms with inline validation; English and Urdu strings.

## 5. Security checks

- Brute-force and credential-stuffing protection tested.
- Token tampering, replay of old refresh tokens and cross-school token reuse tests.
- Membership revoked mid-session: next request must fail.
- Role change takes effect without waiting for token expiry (token version or short cache).
- Support access cannot be created by the platform without the school's approval.

## 6. Pakistan notes

- Phone is often the primary identifier for parents; support phone-first sign-in with verified one-time codes.
- Support SMS and WhatsApp delivery for codes with provider failover and per-school sender names.
- Expect shared devices in families; make session timeouts and sign-out obvious.

## 7. Testing

- Unit: permission evaluation, scope filters, token rotation.
- Integration: provisioning, invite-accept-sign-in, switch school, suspend school.
- Isolation: every existing table via the harness; membership and user visibility rules (a school sees only its own members' safe columns).
- Security: automated tests for the tampering cases above.
- E2E (Playwright): platform admin creates school; school admin invites teacher; teacher signs in with MFA.

## 8. Deliverables and definition of done

- [ ] Platform console live in staging.
- [ ] Sign-in, MFA, invitations, school switching working.
- [ ] Roles, permissions and scopes managed in UI and enforced in API.
- [ ] Audit log viewer and approval engine usable.
- [ ] Isolation suite green in CI for all tables, run as `school_app`.
- [ ] Threat model document reviewed.

## 9. Pitfalls

- Putting permissions in long-lived tokens.
- Letting the school switch accept an unchecked school ID.
- Platform reporting that queries school tables directly with an overprivileged role.
- Granting `school_app` insert rights on memberships (only `school_auth` links users to schools).

## 10. Multi-branch requirements (added)

- Implement branch management (BRN-01..04, BRN-17): create and close branches, one main branch, branch principal.
- Compute the user's branch scope on each request from `school_memberships.all_campuses` and `user_campus_access`, cache it with tenant-prefixed keys, and set `app.campus_scope` in the same transaction as `app.school_id`. A missing scope must hide branch rows.
- Provision a school with a main branch and set the first administrator to `all_campuses = true` (only the account service role can change that flag).
- Permission model: permission plus scope (school, branch, section, own children). Add branch-level role templates.
- Frontend: branch switcher with an "all branches" option for users who have it; remember the choice per session.
- Tests: Branch 1 user cannot read, write or create Branch 2 rows; scope changes apply without waiting for token expiry; a user cannot widen their own scope; School B cannot use School A branch IDs.
