# Phase 03: Academics, Timetable and Attendance

**Goal:** teachers can run the school day: know their classes, mark attendance, record diaries and lesson plans; parents are alerted to absences.
**Effort:** 6–8 weeks. **Feature IDs:** ACD-01..10, TTB-01..11, ATT-01..13, RPT (attendance dashboards).
**Prerequisites:** Phases 01 and 02. Messaging basics from Phase 06 (SMS and WhatsApp sending) are pulled forward for absence alerts.

## 1. Objectives

- Teacher assignments, lesson plans, diary and syllabus tracking.
- A conflict-free timetable builder with substitutions.
- Fast, offline-tolerant attendance for students and staff, with absence alerts.
- Leave workflows for students and staff.

## 2. Data model

From the schema: `teacher_assignments`, `syllabus_units`, `lesson_plans`, `calendar_events`, `periods`, `timetables`, `timetable_entries`, `substitutions`, `student_attendance` (partitioned by date), `staff_attendance`, `attendance_devices`, `leave_types`, `leave_requests`, `leave_balances`, `student_subjects`, `staff`.

Add: diary entries, attendance locks per section and date, attendance correction requests, device events inbox, shift definitions, curriculum versions.

## 3. Backend guidelines

### Academics
- Assignments tie staff, section and subject for one academic year; prevent overlaps that exceed workload rules (configurable).
- Lesson plans: draft, submitted, approved states using the Phase 01 approval engine; versions kept.
- Syllabus coverage: computed from completed units per class-subject; expose as a query view.
- Curriculum is versioned; old years keep their copy.

### Timetable
- Use the database constraints in the schema as the final guard: unique teacher, room and section per period and weekday. Surface violations as friendly errors.
- Builder API accepts drafts and validates the whole draft, returning all conflicts together.
- Elective groups: entries share a period with different teachers and rooms via `group_name`.
- Publishing creates an immutable version with an effective date; edits create a new version.
- Substitution suggestions: free teachers at that period, same subject or department first, fair-share rotation.
- Automatic generation is a later enhancement: treat it as an optimisation job (constraint solver) producing a draft; never auto-publish.

### Attendance
- One row per enrolment, date and optional period (unique constraint handles duplicates).
- Marking endpoint accepts a batch with a client-generated idempotency key and per-row client timestamp; the server decides last-write-wins with audit.
- Locks: after the cut-off the register is locked; corrections go through requests and approvals.
- Absence alerts: domain event → outbox → notification job. Apply de-duplication (one alert per student per day), respect opt-outs and custody rules, send in batches.
- Device integration: devices post events to a signed endpoint; store raw events, then process into attendance. Handle clock drift and duplicate taps.
- Leave: approved leave pre-marks attendance as excused; cancelling leave reverts.
- Staff attendance links to HR later; keep tables compatible.
- Partition maintenance: scheduled job creates next year's partitions and re-applies row-level security to new partitions (see schema notes).
- Reports read from summary tables refreshed by jobs for large schools; avoid scanning raw rows for dashboards.

## 4. Frontend guidelines

- Teacher home: today's periods, pending attendance, diary tasks. One tap into the roster.
- Attendance roster: large touch targets, default to present, keyboard shortcuts on desktop, sticky save, visible sync status; works offline with a local queue (IndexedDB) and retry.
- Timetable builder: grid by section, teacher and room views; drag and drop; live conflict panel; printable output.
- Substitution board for the coordinator.
- Leave inbox for teachers and administrators; parent leave request form (Phase 06 portal reuses components).
- Lesson plan editor with templates and review comments.
- Dashboards: attendance today, shortage list, syllabus completion.

## 5. Security and privacy

- Teachers see only assigned sections; substitutes gain temporary access for the covered period.
- Audit every attendance correction and lock override.
- Device endpoints require per-device keys, rotation and rate limits.

## 6. Pakistan notes

- Support morning and evening shifts, Friday half-days and Ramadan timetables through period structures per date range.
- SMS and WhatsApp alerts must work in Urdu; allow school-specific templates and sender names.
- Power cuts and weak connectivity make offline marking essential; test on low-end Android phones.
- Many schools have 50 or more students per section; design rosters for speed.

## 7. Testing

- Unit: conflict detection, substitution ranking, shortage calculation.
- Integration: timetable publish and versioning, attendance batch idempotency, lock and correction flow, leave to attendance.
- Isolation: teacher scope (cannot mark another section), tenant isolation on partitions including direct partition access denied.
- Performance: 30,000 attendance marks submitted within a morning window; verify queue and notification throughput.
- E2E: teacher marks attendance offline then reconnects; parent receives alert.

## 8. Deliverables and definition of done

- [ ] Timetables published for a pilot school with zero conflicts.
- [ ] Attendance marking proven offline and under peak load.
- [ ] Absence alerts delivered and de-duplicated.
- [ ] Leave workflows complete.
- [ ] Partition maintenance job tested; isolation verified on partitions.
- [ ] Dashboards and registers print correctly.

## 9. Pitfalls

- Querying raw attendance for dashboards at scale.
- Sending alerts before the register is final (use a short grace window and an "absent after cut-off" rule).
- Forgetting row-level security on newly created partitions.
- Letting timetable edits rewrite history instead of versioning.

## 10. Multi-branch requirements (added)

- Timetables, periods, calendar events and exams carry the branch (BRN-11); teachers working at several branches get conflict checks across branches including travel time.
- Attendance rows take their branch from the enrolment (trigger in the schema); dashboards and registers filter by branch.
- Branch holidays and working days override school defaults.
- Absence alerts and shortage lists run per branch scope.
- Test partitions together with branch scope (direct partition access denied; scope policy present on every partition).
