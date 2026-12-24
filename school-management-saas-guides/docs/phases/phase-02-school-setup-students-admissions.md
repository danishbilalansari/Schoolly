# Phase 02: School Setup, Students and Admissions

**Goal:** a school can describe its structure, import its students and guardians, run admissions and keep a clean student record.
**Effort:** 6–8 weeks. **Feature IDs:** SET-01..16, ADM-01..11, SIS-01..16, PLT-13 (import).
**Prerequisite:** Phase 01.

## 1. Objectives

- Complete school configuration wizard.
- Student, guardian and family records with history.
- Online admissions funnel that converts into enrolled students.
- Reliable bulk import, the main way schools move onto the system.

## 2. Data model

From the schema: `campuses`, `academic_years`, `terms`, `holidays`, `rooms`, `departments`, `school_settings`, `custom_field_definitions`, `number_sequences`, `classes`, `sections`, `subjects`, `class_subjects`, `students`, `guardians`, `student_guardians`, `student_documents`, `student_consents`, `certificates`, `enquiries`, `enquiry_followups`, `applications`, `application_documents`, `admission_tests`, `enrollments`, `files`, `import_jobs`.

Add: family groups table, grading scale tables (already present), status history table for students, registration compliance table (SET-15), document template table, province rule pack configuration.

## 3. Backend guidelines

### Setup module
- One current academic year per school (partial unique index). Prevent overlapping years and terms.
- Section uniqueness per year, class and campus (already a constraint).
- Number sequences: generate numbers with a row lock or sequence-per-school pattern inside the same transaction as the record. Gaps are acceptable, duplicates are not.
- Custom fields: store definitions in a table, values in `jsonb`. Validate against definitions on write. Limit count and size.
- Rule packs: store province-specific rules (fee increase limits, billing periods) as versioned configuration with effective dates.

### Students module
- Student creation is an aggregate operation: student, guardians, links, enrolment, fee plan hook (event), portal invitations.
- Validate CNIC and B-form formats; store identity numbers encrypted; expose masked values by default and require a permission to reveal (audited).
- Duplicate detection: normalise names, compare birth date and guardian phone; warn rather than block.
- Enrolment is one row per student per academic year. Promotion creates new enrolments; never overwrite.
- Status transitions follow an explicit state machine; every change writes history and an audit entry. Withdrawal requires clearance checks via contracts (fees, library, assets) that later phases implement; until then they return "clear".
- Custody and access restrictions are checked by pickup, portal and messaging features later; expose them now through a contract.
- Documents use the files service: scan, private storage, signed links, tenant path prefix.
- Certificates: serial numbers from sequences; verification code and public QR verification endpoint that reveals only minimal data (valid or invalid, name, issue date).

### Admissions module
- Public endpoints (application form, status check) are unauthenticated but scoped by school subdomain; add CAPTCHA, rate limits and strict validation. Resolve the school from the domain, never from user input beyond that.
- Application status is a state machine: submitted, under review, test scheduled, offered, accepted, enrolled, rejected, withdrawn, waitlisted.
- Conversion to student is one transaction and idempotent.
- Capacity check at offer and enrolment, with override permission and audit.
- Funnel analytics from SQL views, not in-memory calculation.

### Import module
- Template downloads per entity with column explanations in English and Urdu.
- Pipeline: upload → parse → validate (row by row, collecting all errors) → preview → commit in batches → report.
- Run as a background job carrying school context; make it resumable and idempotent (import key per row).
- Support dry run and rollback of a completed import for a limited time.
- Common checks: duplicate admission numbers, missing classes, invalid dates, guardian phone formats.

## 4. Frontend guidelines

- Setup wizard with progress, save-as-you-go and validation before moving on.
- Student directory: server-side search, filters (class, section, status, campus), saved views, bulk actions.
- Student 360° page with tabs (profile, guardians, enrolment history, documents, consents, timeline) and role-sensitive fields.
- Forms in two columns on desktop, single column on mobile; autosave drafts for long forms.
- Admissions pipeline board with drag between stages and an application detail drawer.
- Public application form: mobile-first, resumable, Urdu and English.
- Import screen showing step progress, errors grouped by type and downloadable error file.
- ID card and certificate designers using templates; bulk PDF generation as background jobs.

## 5. Security and privacy

- Student and guardian data is personal data of children: restrict list endpoints by scope, paginate, and audit exports.
- Mask identity numbers; encrypt at rest at field level.
- Public endpoints must not reveal whether a given child or phone number exists.
- Photos and documents only via short-lived signed links.

## 6. Pakistan notes

- Capture father's name and guardian CNIC as common local practice; support multiple guardians and unofficial guardians.
- Names may have varying transliterations; keep an Urdu name field alongside the English name and search both.
- Admission cycles vary (April and August starts are common); academic years and terms must be fully configurable.
- SET-15 and SET-16: store registration number, expiry and approved tuition; show renewal reminders; keep province rules configurable because they are changing.
- Many schools start from paper or Excel registers; invest in import quality and a migration checklist.

## 7. Testing

- Unit: state machines, number generators, validators, duplicate matching.
- Integration: create student aggregate, promotion, withdrawal blocks, application conversion idempotency.
- Isolation: every new table; guardians shared across siblings only inside a school; public endpoints cannot cross schools.
- Import: large files (50,000 rows), malformed files, repeated uploads.
- E2E: school onboarding, import, admission to enrolment.

## 8. Deliverables and definition of done

- [ ] A new school can be configured and loaded with real data in under one day.
- [ ] Student lifecycle and history complete; certificates and ID cards generated.
- [ ] Admissions funnel live with public form.
- [ ] Import tool proven on realistic spreadsheets.
- [ ] Isolation suite extended and green.
- [ ] Urdu and English labels complete for all screens.

## 9. Pitfalls

- Storing class on the student instead of in enrolments.
- Hard-coding one province's rules.
- Allowing public forms to pass a school ID.
- Importing without a preview; mistakes at scale are very hard to undo.

## 10. Multi-branch requirements (added)

- Branch setup (BRN-05, BRN-06): rooms, periods, sections, holidays and settings per branch with school-level defaults; numbering per branch through `number_sequences.campus_id`.
- Students, enquiries and applications carry the branch; enrolment branch must equal the section's branch (database-enforced).
- Student transfers between branches (BRN-07) through `student_campus_transfers`: request, approval, effective date, new enrolment, history retained, dues policy applied.
- Family view across branches (BRN-16): one guardian linked to children in different branches.
- Import: templates include a branch column (name or code); imports respect the importing user's branch scope.
- Directory filters and saved views include branch; branch administrators see only their branches.
