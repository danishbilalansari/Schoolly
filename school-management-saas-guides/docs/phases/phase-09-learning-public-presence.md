# Phase 09: Learning, Public Presence and Support

**Goal:** extend into online learning, a public school website, alumni engagement and a helpdesk.
**Effort:** 6–8 weeks. **Feature IDs:** LMS-01..08, EXM-19, WEB-01..05, ALU-01..04, HLP-01..04, PLT-17.
**Prerequisites:** Phases 01 to 06.

## 1. Objectives

- Course spaces, assignments and online tests integrated with the timetable, enrolments and results.
- A simple school website and public admission pages managed by the school.
- Alumni records and a support desk for schools.

## 2. Data model

From the schema: `courses`, `course_materials`, `homework`, `homework_submissions`, `questions`, `online_tests`, `online_test_questions`, `test_attempts`, `live_classes`, `alumni`, `donations`, `files`.

Add: website pages, media library, navigation menus, page versions, contact messages, discussion threads and posts, rubrics, plagiarism check results, platform content library with sharing rules, support tickets, ticket comments, knowledge base articles, satisfaction ratings.

## 3. Backend guidelines

### Learning management
- A course attaches to a teacher assignment (staff, section, subject); enrolment access derives from section enrolment so there is nothing to maintain twice.
- Materials: files via the files service; large videos hosted on a video service, not your API servers.
- Assignments: due dates, late policy, resubmission, rubric-based grading; feedback visible to the student and guardians per policy.
- Online tests: server-side timing and state; answer keys never leave the server before submission; randomization seeds stored per attempt; auto-save answers; resume after disconnect within limits; automatic submission at expiry; objective questions auto-graded, subjective routed to teachers; integrity logs (tab switches, timing anomalies) treated as signals for staff, not automatic penalties.
- Live classes: create meetings through Google Meet, Zoom or Teams integrations; record attendance from provider data where available; never embed provider secrets in the browser.
- Content sharing across schools only through an opt-in platform library with explicit publishing and attribution.
- Results from online tests can flow into Phase 04 marks through a contract with teacher confirmation.
- Plagiarism checks via an external service, with consent and clear policy.

### Website and public portal
- Public sites render per school domain from tenant data; cache aggressively with tenant-keyed caches and purge on publish.
- Page editor stores sanitised content (allow-list HTML or structured blocks); never store raw script content.
- Draft, schedule, publish, version and rollback.
- Public forms (contact, admissions) use CAPTCHA, rate limits and spam filtering.
- SEO fields, sitemap and sharing previews per school; custom domain with managed certificates.
- Public fee-structure and registration notice pages generated from Phase 02 and 05 data when the school opts in.

### Alumni
- Created at graduation; consent for contact is explicit; allow alumni to update their own profiles through a lightweight account; donation receipts through the fee and accounting contracts.

### Helpdesk
- Tickets from school users to the platform team, with priority, assignment, SLA timers and escalation.
- Attachments scanned; ticket data is scoped to the school; support agents see tickets across schools but not school records without approved support access.
- Knowledge base searchable in English and Urdu.

## 4. Frontend guidelines

- Learning: course home, materials, assignment submission, test player (full-screen friendly, resilient to reloads), grading queue for teachers.
- Website builder: block-based editor with live preview, media picker, mobile preview.
- Alumni portal: simple profile and events.
- Helpdesk widget inside the app with context capture (page, role, school, app version) and screenshot attach.
- Offline-friendly submission uploads with resume.

## 5. Security

- Test integrity: prevent answer leakage through APIs and source code; rate-limit attempt endpoints.
- User-generated content (forum posts, pages): sanitise and moderate; block executable uploads.
- Public pages must not leak private tenant data through caches or error pages.

## 6. Pakistan notes

- Lessons and videos are heavy for mobile data; support download for offline viewing, low-resolution options and links to external hosting.
- Support Urdu content, right-to-left formatting and mathematical or scientific text.
- Many schools need a simple website mainly to show admissions, results notices and contact details; favour templates over complex builders.

## 7. Testing

- Unit: test timing, scoring and randomization.
- Integration: assignment lifecycle, test attempt resume and expiry, page publish cache purge, ticket SLA.
- Isolation: courses, submissions and tests per school; public site cache keys; ticket visibility.
- Load: a whole school starting a timed test at once.
- E2E: teacher creates a test, students take it, results flow to the marks screen.
- Security: XSS attempts in pages and posts; answer-key leakage checks.

## 8. Deliverables and definition of done

- [ ] Course, assignment and test flows used by a pilot class.
- [ ] School website published on a school subdomain and a custom domain.
- [ ] Alumni and donation flows working.
- [ ] Helpdesk operational with SLAs.
- [ ] Isolation suite green.

## 9. Pitfalls

- Sending answer keys to the browser.
- Hosting video on application servers.
- Caching public pages without tenant-aware keys.
- Treating integrity logs as proof of cheating.

## 10. Multi-branch requirements (added)

- Courses follow sections and therefore branches; learning content can be shared across a school's branches by choice.
- Website: one school site with a page per branch (address, contacts, admissions), or separate branch sites on subdomains; public admission forms ask for the branch.
- Helpdesk tickets record the branch of the requester.
