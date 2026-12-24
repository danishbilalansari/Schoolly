# Phase 04: Examinations, Results and Promotion

**Goal:** from exam planning to published report cards and promotion, with accurate calculations and strong controls.
**Effort:** 6–8 weeks. **Feature IDs:** EXM-01..18, EXM-20, SIS-09 (promotion), SIS-12 (certificates extended), RPT (results).
**Prerequisites:** Phases 02 and 03. Phase 06 notifications for result alerts if available.

## 1. Objectives

- Configure exams and papers, schedule them, enter and verify marks.
- Compute grades, GPA, ranks and pass or fail by configurable rules.
- Produce bilingual report cards in bulk and publish results under control.
- Promote or graduate students with approvals.

## 2. Data model

From the schema: `grading_scales`, `grade_bands`, `exams`, `exam_papers`, `invigilations`, `marks`, `report_cards`, `questions` (bank), plus `enrollments`, `class_subjects`, `rooms`.

Add: exam components (theory, practical, internal) per paper, result sets and aggregation rules, ranking snapshots, moderation log, re-check requests, seating plans, promotion rule definitions and decisions, transcript tables.

## 3. Backend guidelines

### Setup and scheduling
- Exam belongs to a year and optionally a term; status flows draft → scheduled → marking → verified → published → closed.
- Papers are unique per exam, class and subject; maximum and pass marks validated (pass not above maximum).
- Scheduling checks conflicts for students (clashing papers), rooms (capacity and double booking) and invigilators (overlaps and workload).
- Seating plans: generate by roll number or randomized; store so admit cards stay consistent.

### Marks
- Entry grid per paper and section; import from spreadsheet with validation. Marks must be between zero and maximum; absent and exempt markers are distinct from zero.
- Maker-checker: entered by teacher, verified by coordinator, locked by examination officer. A locked paper reopens only with an approved reason, fully audited.
- Keep marks history: every change records before, after, user and reason.

### Calculation engine (high-risk code: make it a pure, heavily tested library)
- Inputs: marks, weights, grade bands, rules. Outputs: subject results, totals, percentage, GPA, grade, rank, pass or fail.
- Rules to support: weighted components, best-of, minimum per component, grace marks (capped and logged), compulsory subjects, supplementary eligibility, attendance threshold, rounding mode (state it explicitly), tie-breaking.
- Version rule sets; store which version produced each published result so past results can be reproduced.
- Property tests plus golden-file tests from real past result sheets supplied by pilot schools.
- Computation runs as a background job per class, writing a result snapshot; publishing copies the approved snapshot.

### Report cards and publication
- Template-driven PDF generation (HTML-to-PDF or a PDF library), English and Urdu, with right-to-left shaping tested using real Nastaliq text.
- Bulk generation as background jobs, one file per student stored privately; zip download for staff.
- Publication by class with a scheduled release; parents see nothing before publication.
- Re-checking requests: parent or student submits, teacher re-evaluates, corrected result creates a new snapshot version and notifies the family.
- Transcripts and consolidated result sheets assembled from published snapshots only.

### Promotion
- Rules per class: minimum aggregate, compulsory subject pass, attendance, discipline holds, fee clearance (optional, configurable and visible, because it is contentious).
- Output is a proposed list; coordinator reviews and overrides with reasons; approval creates next-year enrolments in bulk, idempotently.
- Graduation creates completion records and optionally alumni entries.

### Question bank and papers
- Questions by subject, chapter, type, difficulty and tags; paper builder with approval and versioning; printable paper with secure access and download audit.

## 4. Frontend guidelines

- Exam planner with calendar and conflict panel.
- Marks grid with keyboard navigation, paste from spreadsheets, inline validation, autosave, progress indicator of completion per paper.
- Result review screens: class overview, anomalies (outliers, missing marks), grade distribution.
- Report card designer: template editor with live preview in both languages.
- Publication console with confirmation steps and rollback of scheduled release.
- Parent and student views of published results (read-only) with comparison to previous exams.

## 5. Security and controls

- Marks and results are among the most sensitive academic data; restrict by scope and role; log all views of unpublished results.
- Prevent publication without verification and approvals.
- Paper files stored encrypted with limited access; downloads logged.

## 6. Pakistan notes

- Support marks-based percentage reporting and grade bands used locally, as well as GPA for Cambridge-style schools.
- Board-linked classes (matric and intermediate) need board registration and roll number data exports; formats differ by board and province, so keep them configurable.
- Report cards often carry Urdu subject names and teacher remarks; test font embedding and long names.
- Results season causes peaks: schedule bulk jobs off-peak, publish in waves and pre-warm caches.

## 7. Testing

- Unit and property tests for the calculation engine (this is the most important test suite of the phase).
- Integration: marks lifecycle with locks, publication gating, re-check versioning, promotion idempotency.
- Isolation: results and papers per school; parent sees only own child's published results.
- Performance: calculate and render 5,000 report cards within the agreed window.
- E2E: marks entry to published report card to parent view.
- Reconcile with real historical results supplied by pilot schools.

## 8. Deliverables and definition of done

- [ ] Calculation engine validated against real sheets.
- [ ] Report cards in English and Urdu print correctly.
- [ ] Controlled publication with audit.
- [ ] Promotion run on a pilot school's data with approvals.
- [ ] Performance targets met on result-day simulation.
- [ ] Isolation suite green for all new tables.

## 9. Pitfalls

- Mixing calculation with controllers or UI; keep it isolated.
- Rounding differences between the screen, PDF and exports.
- Editing published results in place instead of versioning.
- Parents seeing partially entered marks.

## 10. Multi-branch requirements (added)

- Exams can be school-wide (NULL branch) or branch-specific; papers, seating and invigilation are per branch.
- Marks and report cards take their branch from the enrolment; result analysis supports one branch, several branches or school-wide comparison.
- Promotion runs per branch; cross-branch promotion creates a transfer record.
- Publication and report-card templates can be branch-specific (headers, principal signature).
