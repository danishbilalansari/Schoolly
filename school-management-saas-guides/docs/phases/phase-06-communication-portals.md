# Phase 06: Communication and Portals

**Goal:** parents, students and teachers have their own apps; the school can reach families reliably by SMS, WhatsApp, push and email.
**Effort:** 6–8 weeks. **Feature IDs:** COM-01..14, POR-01..10, ATT-07 (alerts), FEE-16, FEE-19 (portal payments).
**Prerequisites:** Phases 01 to 05. A thin sending service may already exist from Phase 03.

## 1. Objectives

- A notification platform with templates, scheduling, retries and delivery tracking.
- Parent, student and teacher experiences that feel simple on a mid-range phone.
- Safe parent–teacher messaging.
- A mobile strategy: installable PWA first, native apps when justified.

## 2. Data model

From the schema: `announcements`, `announcement_receipts`, `message_templates`, `outbound_messages`, `conversations`, `conversation_members`, `messages`, `meeting_slots`, `surveys`, `survey_responses`, `notifications`.

Add: delivery attempts, provider accounts per school (references into the vault), message credit ledger, user notification preferences, push device tokens, consent and opt-out records, WhatsApp template approvals, emergency broadcast acknowledgements, moderation flags and keyword rules.

## 3. Backend guidelines

### Notification service
- Everything goes through one pipeline: event → rule (who, which channel, which template) → outbound message row → worker → provider → status callback.
- Channel fallback order configurable per message type (for example push, then WhatsApp, then SMS).
- Idempotent creation (unique key per event and recipient) so retries do not duplicate messages.
- Rate limiting per school and per provider; throttled batches for campaigns; priority lanes (emergency and absence alerts before marketing-style notices).
- Delivery status callbacks update rows; track cost and credits per school; alert when credits run low.
- Respect opt-outs, quiet hours and custody restrictions. Emergency notices ignore opt-outs but are logged.
- Template management: variables with validation, English and Urdu versions, preview. WhatsApp Business requires pre-approved templates: model approval status and block sending of unapproved templates.
- Provider abstraction with at least two providers per channel and automatic failover.

### Announcements and messaging
- Audience targeting by campus, class, section, role, custom group; resolve recipients at send time inside the tenant context.
- Read receipts and acknowledgement tracking for circulars.
- Parent–teacher messaging: restrict to teachers assigned to the child; business hours and quiet hours; report and moderation tools; retention policy; no messaging to children's personal accounts without school policy.
- Meeting booking: slot generation, double-booking prevention, reminders.
- Surveys and consent forms with signed responses.

### Portal APIs
- Parent endpoints always take a `studentId` and verify an active guardian link with portal access and no custody block. Never rely on the client to supply a guardian or school.
- Student endpoints resolve the student from the account itself.
- Teacher endpoints use assignment scope.
- Aggregate endpoints (parent home, teacher home) return exactly what the screen needs to minimise mobile requests.
- Online fee payment from the portal reuses Phase 05 payment-link flows with idempotency.

### Real time
- SignalR or an equivalent for in-app updates, with groups named `school:{id}:...`; authorize group joins against membership and role. Use a Redis backplane or managed service when scaled out.

### Push
- Register device tokens per user and school; remove tokens on sign-out; use topic-free, per-user sends to avoid cross-school leaks.

## 4. Frontend guidelines

- **Parent:** child switcher at top, a home that answers "is my child in school, any dues, anything new"; attendance calendar, homework and diary, results with trends, fee dues with one-tap pay and receipt download, notices, leave request, messages, documents.
- **Student:** timetable, homework, results, notices, library.
- **Teacher:** today view, attendance, diary and homework, marks entry, messages, leave.
- Admin tools: notice composer with audience preview and count, template library, delivery report with failures, credit dashboard.
- PWA: installable, offline shell, cached read-only views, background sync for queued actions.
- Mobile apps (React Native) once PWA usage data justifies them; share API client and design tokens; add push, biometric unlock and camera features.
- Urdu right-to-left throughout; test with real parents' typical phones; keep screens light and fast.
- Accessibility and large-text support.

## 5. Security and privacy

- Portal accounts hold children's data; enforce MFA or one-time codes for sensitive actions (payments, document downloads).
- Contact data (phones, emails) is sensitive: never expose guardians' contact details to other families or to students.
- Strict content security policy and safe rendering of user-written messages (escape everything).
- Moderation logs retained for safeguarding reviews.

## 6. Pakistan notes

- WhatsApp is the dominant channel; SMS is the fallback and is often needed for verification. Branded or masked SMS sender names may require registration with providers; plan lead time.
- Parents often share a phone or have one phone for several children; the child switcher and per-child permissions matter.
- Urdu content in SMS needs Unicode handling and affects message length and cost; show cost estimates before sending.
- Data costs matter: keep payloads small and images optimised.

## 7. Testing

- Unit: template rendering, recipient resolution, fallback logic.
- Integration: duplicate events, provider failure and failover, status callbacks out of order, credit exhaustion.
- Isolation: a parent cannot request another child or another school; SignalR group joins; push tokens; templates and credits per school.
- Load: send 200,000 messages through the queue within an agreed window without delaying emergency messages.
- E2E: absence → alert → parent opens portal → pays fee.
- Usability testing with real parents and teachers.

## 8. Deliverables and definition of done

- [ ] Notification service with at least one SMS and one WhatsApp provider live.
- [ ] Parent, student and teacher experiences usable on low-end phones.
- [ ] Safe messaging with moderation and quiet hours.
- [ ] Online payment from the parent portal works end to end.
- [ ] Delivery reporting and credit tracking available to schools.
- [ ] Isolation suite extended and green.

## 9. Pitfalls

- Sending from request threads.
- Treating push tokens as global instead of tenant-aware.
- Letting message templates bypass approval where the provider requires it.
- Not supporting several children per parent properly.

## 10. Multi-branch requirements (added)

- Announcements and messages target a branch, several branches or the whole school (BRN-12); audience previews show counts per branch.
- Templates and sender identities can be set per branch with school defaults.
- Parent portal: a parent with children in different branches sees them all in one child switcher; notices follow each child's branch.
- Teacher workspace shows only the branches and sections the teacher serves.
- Notification credits tracked per school with optional per-branch budgets.
