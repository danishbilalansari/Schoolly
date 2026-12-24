# Complete Feature Catalogue

Each feature has an ID and a phase (`P00` to `P11`). Use IDs in tickets, test cases and release notes.
Priority: **M** = must have at launch of that phase, **S** = should have, **C** = could have later.

---

## PLT Platform administration (Phase 01, 10, 11)

- PLT-01 (P01, M) Register, approve and provision a school; create first administrator.
- PLT-02 (P01, M) School lifecycle states: trial, active, suspended, closed. Suspended schools are read-only.
- PLT-03 (P01, M) Subscription plans with price per student, module entitlements and limits (users, students, storage, messages).
- PLT-04 (P01, S) Trial periods, renewals, upgrades, downgrades, cancellations.
- PLT-05 (P05, S) Subscription invoices and payment collection from schools; dunning and reminders.
- PLT-06 (P01, M) Per-school feature flags and module toggles; staged rollouts.
- PLT-07 (P01, M) Per-school branding: logo, colours, subdomain, document headers, sender names.
- PLT-08 (P11, S) Custom domains with managed certificates.
- PLT-09 (P01, M) Platform dashboard: schools by status, students, users, MRR, trial conversion.
- PLT-10 (P10, S) Usage metering: students, storage, messages, API calls per school.
- PLT-11 (P01, M) Time-limited, school-approved, logged support access.
- PLT-12 (P01, M) Tenant onboarding wizard with checklist and progress tracking.
- PLT-13 (P02, M) Guided data import (Excel/CSV) with preview, validation, row-level errors and rollback.
- PLT-14 (P11, M) Tenant offboarding: export all data, then verified permanent deletion.
- PLT-15 (P11, M) Restore a single school from backup without affecting others.
- PLT-16 (P01, S) Platform announcements and maintenance windows.
- PLT-17 (P09, S) Support ticketing, knowledge base and FAQs.
- PLT-18 (P01, M) Platform staff roles (super admin, support, billing, implementation) with separate sign-in and mandatory MFA.

## BRN Branch (campus) management (Phases 01, 02 and onward)

- BRN-01 (P01, M) Create, edit, activate and close branches under a school; one main branch.
- BRN-02 (P01, M) Branch profile: name, code, address, city, contacts, principal, opening date, status.
- BRN-03 (P01, M) Branch-scoped user access: all branches or a chosen list; enforced by the database.
- BRN-04 (P01, M) Branch switcher and "all branches" view for authorised users.
- BRN-05 (P02, M) Branch-level setup: rooms, period structure, sections, holidays, working days, settings overrides.
- BRN-06 (P02, M) Branch-level numbering (admission, invoice, receipt, employee numbers) with school fallback.
- BRN-07 (P02, M) Student transfer between branches with approval, effective date and new enrolment; history kept.
- BRN-08 (P07, S) Staff assigned to several branches with dated assignments; timetable and payroll follow the assignment.
- BRN-09 (P05, M) Branch-level fee plans, invoices, receipts, cashier counters and day-close; school-wide plans as defaults.
- BRN-10 (P05, M) Branch cost centres; consolidated and per-branch financial statements; inter-branch entries.
- BRN-11 (P03, M) Branch-level timetables, attendance, exams and calendars.
- BRN-12 (P06, S) Announcements and notifications to one branch, several branches or the whole school.
- BRN-13 (P08, S) Branch-owned vehicles, hostels, library copies, stores and assets.
- BRN-14 (P10, M) Branch dashboards and school-wide comparison reports; filters for one, several or all branches.
- BRN-15 (P11, M) Branch closure workflow (transfer students and staff, move assets, close counters, lock accounts).
- BRN-16 (P02, S) Family view across branches: one guardian, children at different branches.
- BRN-17 (P01, S) Branch-level permission templates (for example branch principal, branch accountant).

---

## IAM Identity and access (Phase 01)

- IAM-01 (M) Sign-in by email, phone or username with password.
- IAM-02 (M) One global identity with many school memberships; explicit school switch.
- IAM-03 (M) Invitations, activation links, password reset, email and phone verification.
- IAM-04 (M) Short-lived access tokens, rotating refresh tokens, session list, remote sign-out.
- IAM-05 (M) Lockout, rate limiting, suspicious-login detection and login history.
- IAM-06 (M) Multi-factor authentication (authenticator app, SMS or WhatsApp one-time code).
- IAM-07 (S) Single sign-on with Google and Microsoft.
- IAM-08 (C) Passkeys.
- IAM-09 (M) Roles and permissions per school; system roles plus custom roles.
- IAM-10 (M) Data scopes: whole school, branch (campus), own sections, own children, own record.
- IAM-11 (S) Temporary delegation (cover for absent staff) with expiry.
- IAM-12 (M) Permission change history; sensitive-action confirmation.
- IAM-13 (M) Audit log of sign-ins, record changes, exports and sensitive record views.
- IAM-14 (S) Bulk user creation from import; parent accounts created automatically from admissions.
- IAM-15 (M) Account recovery with identity checks for staff and administrators.
- IAM-16 (P01, M) Permission catalogue (`module.resource.action`) with sensitivity, step-up and delegation flags; generated constants for backend and frontend.
- IAM-17 (P01, M) Role templates provisioned per school; schools copy and customise roles within a ceiling (no privilege escalation).
- IAM-18 (P01, M) Grants carry scope: school, branch, section, children, self.
- IAM-19 (P01, M) Role assignments limited by branch and dates.
- IAM-20 (P01, M) Data-driven policies with tunable parameters and locked safety rules; condition language evaluated safely.
- IAM-21 (P05, M) Maker-checker and separation-of-duties rules at record and role level.
- IAM-22 (P01, S) Per-user permission overrides (allow or deny) with reason and expiry.
- IAM-23 (P01, S) Delegation with dates; non-delegable permissions refused.
- IAM-24 (P01, M) Step-up verification and reason capture for sensitive actions.
- IAM-25 (P01, M) Field-level masking for identity numbers, salary and medical data, applied to exports, search and AI.
- IAM-26 (P01, M) Effective-access viewer and "why denied" diagnostics for administrators.
- IAM-27 (P10, S) Periodic access reviews and recertification of privileged users.
- IAM-28 (P01, S) Break-glass emergency access with alerts and audit.
- IAM-29 (P01, M) Immediate permission change propagation through `permissions_version`.
- IAM-30 (P01, M) Plan and module entitlements enforced alongside permissions.

## SET School setup and configuration (Phase 02)

- SET-01 School profile: name, registration number, board, type, address, contacts, logo, policies.
- SET-02 Branches (campuses) and buildings; rooms with capacity and type (classroom, lab, hall). See BRN.
- SET-03 Academic years, terms and semesters; one current year.
- SET-04 Working days, shifts (morning/evening), holidays and calendar.
- SET-05 Classes, sections, streams and houses.
- SET-06 Subjects, departments, subject groups and electives.
- SET-07 Class-subject mapping with weekly periods and credits.
- SET-08 Grading scales and grade bands; pass rules.
- SET-09 Numbering formats: admission numbers, roll numbers, invoice, receipt, certificate and employee numbers.
- SET-10 Attendance, leave, fee, promotion and examination policies.
- SET-11 Custom fields and forms for any major record.
- SET-12 Locale: language, right-to-left, time zone, currency, date format.
- SET-13 Document templates (certificates, letters, report cards, challans).
- SET-14 Notification preferences and quiet hours.
- SET-15 Registration compliance record: registration number, expiry, fitness certificate, approved fee schedule, renewal reminders.
- SET-16 Province-specific rule packs (fee increase limits, billing-period rules) held as configuration.

## ADM Admissions and enquiries (Phase 02)

- ADM-01 Enquiry capture from website form, walk-in, phone and social channels.
- ADM-02 Source tracking, follow-up tasks and reminders, pipeline stages.
- ADM-03 Online application form with document uploads and application fee.
- ADM-04 Application numbers; duplicate detection by name, birth date and phone.
- ADM-05 Entrance test and interview scheduling, scoring and remarks.
- ADM-06 Merit lists, seat quotas, waiting lists and offers.
- ADM-07 Offer letters, acceptance tracking, admission fee request.
- ADM-08 One-step conversion to student, guardians, enrolment and fee plan.
- ADM-09 Admissions dashboard: funnel, sources, seats left by class.
- ADM-10 Public application status tracker.
- ADM-11 Sibling recognition and sibling discounts at admission.

## SIS Student information (Phase 02)

- SIS-01 Student profile: identity, birth date, gender, photo, address, previous school, medical flags.
- SIS-02 Child registration (B-form) and guardian CNIC capture with validation.
- SIS-03 Guardians with relation, primary contact, pickup permission and portal access.
- SIS-04 Sibling and family grouping across campuses.
- SIS-05 Custody and access restrictions that block pickup and portal access.
- SIS-06 Enrolment per academic year with section and roll number; full history.
- SIS-07 Status lifecycle: applicant, active, on leave, suspended, transferred, graduated, withdrawn.
- SIS-08 Transfers: section, campus and school, with approvals and certificates.
- SIS-09 Bulk promotion, repeat-year and section reshuffling.
- SIS-10 Student documents with verification and expiry.
- SIS-11 Consent records (photography, trips, medical treatment, data use).
- SIS-12 Certificates: bonafide, character, school-leaving, transfer; QR verification.
- SIS-13 ID cards with photo, QR or barcode; bulk print.
- SIS-14 Student 360° timeline across academics, attendance, fees, discipline and health.
- SIS-15 Searchable directory with saved filters and exports.
- SIS-16 Withdrawal clearance (fees, library, assets) before exit.

## ACD Academics and curriculum (Phase 03)

- ACD-01 Curriculum and syllabus by class and subject; units, topics and learning outcomes.
- ACD-02 Board and curriculum mapping (matric, intermediate, Cambridge, Aga Khan, federal, others).
- ACD-03 Teacher-to-section-and-subject assignments; class teacher designation.
- ACD-04 Lesson plans with templates, review and approval.
- ACD-05 Teaching diary and syllabus completion tracking.
- ACD-06 Academic calendar and events.
- ACD-07 Remedial and enrichment groups; individual education plans.
- ACD-08 Homework and diary entries visible to parents.
- ACD-09 Teacher workload view and balance warnings.
- ACD-10 Curriculum progress dashboards per class and teacher.

## TTB Timetable (Phase 03)

- TTB-01 Period structures per campus, shift and day.
- TTB-02 Manual drag-and-drop timetable builder.
- TTB-03 Hard conflict checks: teacher, room and section double-booking.
- TTB-04 Weekly period requirement checks against class-subject mapping.
- TTB-05 Elective and parallel group scheduling.
- TTB-06 Automatic timetable generation with constraints and preferences (later).
- TTB-07 Versioned, published timetables with effective dates.
- TTB-08 Substitutions: suggestions for free teachers, notifications, history.
- TTB-09 Room and resource booking.
- TTB-10 Printable and shareable timetables per class, teacher and room.
- TTB-11 Exam timetable generator linked to Phase 04.

## ATT Attendance and leave (Phase 03)

- ATT-01 Daily and period-wise student attendance with one-tap roster.
- ATT-02 Statuses: present, absent, late, half day, excused.
- ATT-03 Bulk marking, mark-all-present, copy previous day.
- ATT-04 Offline marking with later sync and conflict handling.
- ATT-05 Correction requests with approval and audit trail.
- ATT-06 Cut-off times and locking of registers.
- ATT-07 Automatic absence alerts to guardians by SMS, WhatsApp and push.
- ATT-08 Student leave requests from parents; approval; auto-excused.
- ATT-09 Staff attendance with check-in, check-out, shifts, late and overtime.
- ATT-10 QR, RFID, biometric and geofenced mobile attendance (devices).
- ATT-11 Shortage warnings and defaulter lists against a threshold.
- ATT-12 Monthly and annual registers; trends by class and student.
- ATT-13 Gate-linked attendance for pickup and drop-off.

## EXM Examinations and results (Phase 04)

- EXM-01 Exam types: monthly, class test, midterm, final, practical, board mock.
- EXM-02 Exam setup per term with papers, maximum and pass marks, weightage.
- EXM-03 Exam scheduling with hall allocation, seating plans and invigilation duty roster.
- EXM-04 Conflict detection for students, rooms and invigilators.
- EXM-05 Admit cards and roll-number slips (bulk PDF).
- EXM-06 Marks entry with spreadsheet-style grid, import and validation.
- EXM-07 Absent, exempt, medical and malpractice markers.
- EXM-08 Moderation, verification and locking; approved re-open with audit.
- EXM-09 Grade, GPA, percentage and weighted aggregate calculation by configurable rules.
- EXM-10 Ranking and tie rules; pass, fail and supplementary rules.
- EXM-11 Report cards with templates, remarks, attendance and co-curricular sections; Urdu and English.
- EXM-12 Controlled publication by class; parent-visible only after publication.
- EXM-13 Transcripts and consolidated result sheets (gazette).
- EXM-14 Result analysis: subject, teacher, class, item and cohort.
- EXM-15 Re-checking requests and re-evaluation workflow.
- EXM-16 Promotion engine with rules, manual overrides and approval.
- EXM-17 Graduation, completion records and alumni hand-off.
- EXM-18 Question bank (types, difficulty, tags) and paper builder with approval and versioning.
- EXM-19 Online exams with timers, randomization, auto-grading and integrity logs (Phase 09).
- EXM-20 Board registration data export (for matric and intermediate boards).

## FEE Fees and payments (Phase 05)

- FEE-01 Fee heads and fee plans per year, class and campus.
- FEE-02 Installments, due dates, one-time and recurring fees.
- FEE-03 Student and family fee accounts; family-level combined challan.
- FEE-04 Bulk invoice generation by class, month or term with preview and background processing.
- FEE-05 Billing-period validation (no billing for vacation months in advance where rules forbid it).
- FEE-06 Concessions, scholarships, sibling and staff-child discounts with approval and validity.
- FEE-07 Late fees with grace periods and caps.
- FEE-08 Printable challans with unique payment reference and QR code.
- FEE-09 Payment channels: counter cash, cheque, bank deposit, 1Bill/1LINK, Raast QR, wallets (JazzCash, Easypaisa), cards.
- FEE-10 Payment notification endpoint that matches payments to invoices automatically and idempotently.
- FEE-11 Partial, advance and excess payments with allocation rules.
- FEE-12 Receipts (print and share); duplicate receipt marking.
- FEE-13 Refunds and reversals with approval; credit notes instead of deleting invoices.
- FEE-14 Cashier counter with day-open and day-close, shift reconciliation.
- FEE-15 Bank and gateway reconciliation with unmatched-payment queue.
- FEE-16 Dues, defaulters and aging; reminder campaigns by SMS and WhatsApp.
- FEE-17 Approved-fee record per year and alerts when proposed increases pass a configured limit.
- FEE-18 Fee-structure notice generator for display at school.
- FEE-19 Parent online payment and installment plans.
- FEE-20 Fee reports: collection, dues, concessions, head-wise, campus-wise, cashier-wise.
- FEE-21 Fee clearance certificates for transfer and withdrawal.

## ACC Accounting (Phase 05)

- ACC-01 Chart of accounts and cost centres by campus and department.
- ACC-02 Automatic journal entries from fees, payroll and purchases.
- ACC-03 Manual journals; posted entries are immutable and balanced; reversals only.
- ACC-04 Income, expenses, vendor bills and petty cash.
- ACC-05 Bank accounts, cashbook and bank reconciliation.
- ACC-06 Budgets with approvals and variance.
- ACC-07 Trial balance, profit and loss, balance sheet, cash flow.
- ACC-08 Financial year and period closing with locks.
- ACC-09 Tax and withholding records as configurable ledgers.
- ACC-10 Export to external accounting software.
- ACC-11 Fixed-asset depreciation postings.

## COM Communication (Phase 06)

- COM-01 Announcements, circulars and notices with audience targeting by campus, class, section, role.
- COM-02 Channels: in-app, push, email, SMS, WhatsApp; fallback order.
- COM-03 Message templates (English and Urdu) with approved-template handling for WhatsApp.
- COM-04 Scheduling, throttling, retries and delivery status tracking.
- COM-05 Per-school message credits, cost tracking and alerts.
- COM-06 Opt-in and opt-out, except mandatory emergency notices.
- COM-07 Parent–teacher messaging with moderation, quiet hours and safeguarding rules.
- COM-08 Group conversations, class channels, read receipts.
- COM-09 Parent–teacher meeting booking with slots.
- COM-10 Surveys, polls and consent forms with signatures.
- COM-11 Emergency broadcast with acknowledgement tracking.
- COM-12 Event-driven notifications: absence, fee due, payment received, result published, homework due, leave decision.
- COM-13 Notification centre with preferences per user.
- COM-14 Birthday, holiday and event reminders.

## POR Portals and apps (Phase 06)

- POR-01 Parent portal: child switcher, attendance, homework, results, fees and payments, notices, leave, messages, documents, transport.
- POR-02 Student portal: timetable, homework, results, library, notices, learning materials.
- POR-03 Teacher workspace: today's classes, attendance, diary, marks, messages, leave.
- POR-04 Admin and staff web app with role-based navigation.
- POR-05 Principal dashboard: academics, attendance, fees, discipline, pending approvals.
- POR-06 Responsive web first; installable PWA.
- POR-07 Mobile apps for parents, teachers and drivers (React Native), push notifications.
- POR-08 Urdu and English interface with right-to-left layout.
- POR-09 Low-bandwidth mode and offline attendance.
- POR-10 Accessibility to WCAG 2.2 AA.

## HRM Human resources (Phase 07)

- HRM-01 Staff records: personal, qualifications, contracts, documents, emergency contacts.
- HRM-02 Departments, designations, reporting lines, campus assignment.
- HRM-03 Recruitment: openings, applicants, screening, interviews, offers.
- HRM-04 Onboarding checklists, policy acknowledgement, account creation.
- HRM-05 Leave types, policies, balances, approvals, calendars.
- HRM-06 Duty rosters, shifts and substitution links to the timetable.
- HRM-07 Document and certification expiry alerts.
- HRM-08 Performance goals, appraisals, classroom observations, feedback.
- HRM-09 Training programmes, attendance and certificates.
- HRM-10 Disciplinary and grievance records with restricted access.
- HRM-11 Exit workflow, clearance, final settlement, experience letters.
- HRM-12 Employee self-service for profile, payslips, leave and attendance.
- HRM-13 Staff directory and organization chart.

## PAY Payroll (Phase 07)

- PAY-01 Salary structures with earnings, allowances and deductions; effective dating.
- PAY-02 Attendance, leave and overtime inputs.
- PAY-03 Loans, advances and recoveries.
- PAY-04 Configurable income tax withholding, EOBI and provincial social security rules.
- PAY-05 Payroll run with preview, variance checks, approval and lock.
- PAY-06 Payslips (PDF) and secure delivery.
- PAY-07 Bank transfer files in supported formats.
- PAY-08 Arrears, bonuses, increments, final settlement.
- PAY-09 Journal postings to accounting.
- PAY-10 Statutory and management payroll reports.
- PAY-11 Separate permission for salary data; maker-checker for runs.

## TRN Transport (Phase 08)

- TRN-01 Vehicles with registration, capacity, insurance and fitness expiry.
- TRN-02 Drivers and attendants with licences and attendance.
- TRN-03 Routes, stops, schedules and student allocation.
- TRN-04 Transport fee plans linked to stops or zones.
- TRN-05 Boarding and drop-off scanning.
- TRN-06 Live vehicle tracking and arrival alerts to parents.
- TRN-07 Fuel, maintenance and incident logs; cost per route.
- TRN-08 Driver and vehicle compliance alerts.
- TRN-09 Capacity and utilization reports.

## LIB Library (Phase 08)

- LIB-01 Catalogue with ISBN lookup, copies and barcodes.
- LIB-02 Issue, return, renew, reserve; limits by member type.
- LIB-03 Fines, lost and damaged items.
- LIB-04 Memberships, borrowing history and reading lists.
- LIB-05 Stock verification and weeding.
- LIB-06 Digital resources and links.
- LIB-07 Library clearance for withdrawals.

## HST Hostel (Phase 08)

- HST-01 Hostels, rooms, beds, allocation and transfers.
- HST-02 Night roll call and attendance.
- HST-03 Outpasses, leave and guardian approval.
- HST-04 Visitors and guardian meetings.
- HST-05 Mess plans, menus, meal attendance and costs.
- HST-06 Hostel fees and deposits.
- HST-07 Complaints and maintenance.

## INV Inventory, procurement and assets (Phase 08)

- INV-01 Item catalogue, stores and stock movements; minimum levels and alerts.
- INV-02 Uniform and book sales at the counter.
- INV-03 Purchase requests, approvals, quotations, purchase orders, goods receipt.
- INV-04 Vendor management and payments.
- INV-05 Asset register, tagging, allocation, transfer, depreciation, disposal.
- INV-06 Maintenance requests and preventive schedules.
- INV-07 Stock take and variance reports.

## HLT Health and wellbeing (Phase 08)

- HLT-01 Health profiles: allergies, conditions, blood group, emergency plans.
- HLT-02 Immunization records.
- HLT-03 Clinic visits and first-aid log; parent notification.
- HLT-04 Medication consent and administration log.
- HLT-05 Counselling appointments and confidential notes (separate permission).
- HLT-06 Safeguarding concerns, escalation and case management.
- HLT-07 Access logging on every health and counselling record view.

## DSC Behaviour and discipline (Phase 08)

- DSC-01 Incident reporting with category and severity.
- DSC-02 Investigation, actions, meetings and follow-up.
- DSC-03 Merit and demerit points, house points.
- DSC-04 Anonymous anti-bullying reports.
- DSC-05 Parent notification and acknowledgement.
- DSC-06 Escalation rules for serious incidents.

## FRO Front office and campus safety (Phase 08)

- FRO-01 Visitor registration, badges and check-out.
- FRO-02 Gate passes and early-leave approvals.
- FRO-03 Verified student pickup against authorized guardians.
- FRO-04 Call, courier and correspondence logs.
- FRO-05 Complaints and suggestions with service deadlines.
- FRO-06 Lost and found.
- FRO-07 Emergency drills and evacuation records.

## ACT Activities, events and cafeteria (Phase 08)

- ACT-01 Clubs, sports teams, houses, fixtures, results and awards.
- ACT-02 Events and trips with registration, consent and payment.
- ACT-03 Achievement records and certificates.
- ACT-04 Cafeteria menus, allergen warnings and prepaid wallet.
- ACT-05 Point of sale and daily sales reports.

## LMS Learning management (Phase 09)

- LMS-01 Course spaces per section and subject; materials and links.
- LMS-02 Assignments with submissions, rubrics, feedback and late rules.
- LMS-03 Quizzes and online tests with question bank.
- LMS-04 Live class scheduling through Google Meet, Zoom or Teams; attendance capture.
- LMS-05 Discussion forums and announcements per course.
- LMS-06 Progress tracking and learning gap indicators.
- LMS-07 Content library per school and an opt-in platform library.
- LMS-08 Plagiarism checks and integrity tools.

## ALU Alumni (Phase 09)

- ALU-01 Alumni directory with consent.
- ALU-02 Events, newsletters, mentoring.
- ALU-03 Donations and receipts.
- ALU-04 Higher-education and career tracking.

## WEB School website and public portal (Phase 09)

- WEB-01 School homepage, about, programmes, facilities, gallery, news and events.
- WEB-02 Page editor, media library, drafts, scheduling and SEO fields.
- WEB-03 Public admission form and status check.
- WEB-04 Public fee-structure and registration notice pages.
- WEB-05 Contact forms with spam protection.

## HLP Helpdesk (Phase 09)

- HLP-01 In-app support requests from school users to the platform team.
- HLP-02 Categories, priorities, assignment, comments, attachments, escalation.
- HLP-03 Knowledge base and guided tours.
- HLP-04 Satisfaction rating and support reports.

## RPT Reporting and analytics (Phases 03–10)

- RPT-01 Role dashboards (principal, administrator, teacher, accountant, HR, parent, student).
- RPT-02 Standard reports for every module with filters and exports (Excel, PDF, CSV).
- RPT-03 Report builder with saved views and scheduling (Phase 10).
- RPT-04 Background report generation with expiring downloads.
- RPT-05 Group analytics for school groups, only with explicit permission.
- RPT-06 Regulatory report formats (board, provincial department).
- RPT-07 Risk indicators: attendance drop, fee default, academic decline (reviewed by staff).
- RPT-08 Data export controls and export audit trail.

## WFL Workflow and documents (Phase 10; basic approvals from Phase 01)

- WFL-01 Configurable multi-step approvals with delegation and escalation.
- WFL-02 Standard flows: admission, transfer, discount, refund, leave, purchase, expense, withdrawal.
- WFL-03 Tasks and reminders.
- WFL-04 Document library with versions, permissions, expiry and search.
- WFL-05 E-signature and QR verification for certificates and letters.
- WFL-06 Calendar with sharing and subscriptions.

## INT Integrations and API (Phase 10)

- INT-01 Payment: 1Bill/1LINK, Raast QR, JazzCash, Easypaisa, card aggregators.
- INT-02 Messaging: SMS providers, WhatsApp Business API, email.
- INT-03 Google Workspace and Microsoft 365 sign-in and calendars.
- INT-04 Biometric, RFID and GPS devices.
- INT-05 Accounting software exports.
- INT-06 Public REST API with per-school keys, scopes and rate limits.
- INT-07 Signed webhooks with retries and delivery log.
- INT-08 Standards: OneRoster and LTI where relevant.

## AI AI assistance (Phase 10)

- AI-01 Draft report-card remarks, notices and lesson plans; always reviewed by a person.
- AI-02 Generate quizzes and practice sets from the curriculum.
- AI-03 Natural-language search over the school's own data, respecting the asker's permissions.
- AI-04 Help assistant for staff and parents.
- AI-05 Summaries of attendance, fees and performance for leaders.
- AI-06 Per-school switch, usage logs, cost limits, prompt-injection defences, no cross-school retrieval.
- AI-07 No automated high-impact decisions (expulsion, rejection, termination).

## SEC Security, privacy and operations (all phases)

- SEC-01 Forced row-level security and isolation test suite.
- SEC-02 Encryption in transit and at rest; field-level encryption for national ID and health data.
- SEC-03 Secrets vault, key rotation.
- SEC-04 Immutable audit logs with tamper evidence.
- SEC-05 Consent, retention schedules, access and correction requests, secure deletion.
- SEC-06 Rate limiting, web application firewall, abuse detection.
- SEC-07 Malware scanning for uploads; private storage with signed links.
- SEC-08 Backups, point-in-time recovery, tested restores, disaster recovery plan.
- SEC-09 Observability: traces, metrics, logs, alerts; per-school usage views.
- SEC-10 Penetration testing and dependency scanning on a schedule.
- SEC-11 Incident response and breach notification playbook.
- SEC-12 Accessibility, localization and low-bandwidth operation.
