# Phase 08: Campus Operations

**Goal:** operate the physical school: transport, library, hostel, inventory and assets, health, discipline, visitors, activities and cafeteria.
**Effort:** 8–10 weeks. Deliver in slices; schools rarely need all of these at once. **Feature IDs:** TRN, LIB, HST, INV, HLT, DSC, FRO, ACT.
**Prerequisites:** Phases 01 to 05; notifications from Phase 06.

## 1. Objectives

- Provide each operational module as an optional, plan-controlled feature.
- Keep records linked to students, staff, fees and notifications so there is no double entry.

## 2. Suggested order (ship in slices)

1. Health, discipline and front office (safety and safeguarding first).
2. Transport (high demand, fee and notification links).
3. Library and inventory.
4. Hostel (only for boarding schools).
5. Activities, events and cafeteria.

## 3. Data model

From the schema: `vehicles`, `routes`, `route_stops`, `transport_allocations`, `boarding_events`, `vehicle_logs`, `books`, `book_copies`, `book_loans`, `book_reservations`, `hostels`, `hostel_beds`, `hostel_allocations`, `outpasses`, `vendors`, `items`, `stores`, `stock_movements`, `purchase_requests`, `purchase_orders`, `assets`, `maintenance_requests`, `health_profiles`, `immunizations`, `clinic_visits`, `counselling_notes`, `incidents`, `disciplinary_actions`, `merit_points`, `visitors`, `gate_passes`, `complaints`, `activities`, `activity_members`, `events`, `event_registrations`, `wallets`, `wallet_transactions`, `menu_items`.

Add as modules are built: GPS position history (partitioned by date), medication log, safeguarding cases, cafeteria sales, mess plans, stock take sessions, drill records, pickup verification log.

## 4. Module guidelines

### Health and wellbeing
- Separate permissions for health, counselling and safeguarding; each view is audited.
- Counselling and safeguarding notes are visible only to named roles, never to general teachers or administrators by default.
- Medication administration needs consent and a signed log entry; show allergies prominently on class registers for relevant staff.
- Safeguarding concerns escalate by rule to designated staff; keep case timelines and outcomes.
- Field-level encryption for sensitive text; retention per policy.

### Discipline
- Incident workflow: report → review → action → parent notification → follow-up → close.
- Serious categories trigger escalation and restrict who can see the details.
- Anonymous reporting channel with abuse controls.
- Merit points feed into house rankings and report card comments (via contracts).

### Front office and safety
- Visitor check-in with photo and ID capture where policy allows; badge printing; host notification.
- Pickup verification: scan or match against authorized guardians and custody restrictions; log every handover; allow temporary pickup tokens sent to the guardian.
- Gate passes need approvals and parent notification.
- Complaint tracking with deadlines and escalation.
- Emergency drill logging.

### Transport
- Routes, stops and allocation with capacity checks; fee plans linked to stop or zone, creating fee lines through Phase 05 contracts.
- Boarding scans from driver app (offline-tolerant) create events and parent notifications.
- GPS: ingest through a high-volume endpoint with device authentication; store positions in a date-partitioned table; compute arrival estimates in a worker; expose live view with short-lived tokens. Keep data retention short.
- Compliance alerts for licence, insurance and fitness expiry.
- Costs: fuel and maintenance logs roll up to cost per route.

### Library
- Barcode scanning at the desk; limits by member type; fines posted to fee accounts through contracts.
- Reservation queue and due-date reminders.
- Clearance contract for withdrawals.

### Hostel
- Allocation respects gender, class and capacity rules; room transfers keep history.
- Night roll call app view; outpass workflow with guardian approval and exit and return logging.
- Mess meal attendance and charges; hostel fees through Phase 05.

### Inventory, procurement, assets
- Stock is a ledger of movements; balances derived; negative stock prevented by constraint or check.
- Purchase workflow uses approvals by amount; vendor bills flow to accounting.
- Asset tags with QR; assignment to rooms or staff; depreciation schedules post to accounting.
- Maintenance requests with priority and SLA.

### Activities, events, cafeteria
- Events with consent and payment; registration capacity and waiting lists.
- Cafeteria wallet: every top-up and spend is a ledger entry; balance cannot go below zero; allergen warnings at point of sale; low-balance alerts.

## 5. Frontend guidelines

- Role-focused screens: nurse station, gate desk, librarian circulation desk, transport dashboard, hostel warden board, store keeper screen.
- Scanner-friendly inputs (focus management for barcode scanners and phone cameras).
- Driver and gate apps use large buttons, offline queue and minimal text.
- Live map with accessible alternatives (lists, status badges).
- Optimised for shared desktop kiosks and phones.

## 6. Security and privacy

- Student location, pickup and health data are high sensitivity: minimise, encrypt, audit and expire.
- Device and GPS endpoints authenticate per vehicle with rotating keys.
- Visitors' personal data has a short retention period.

## 7. Pakistan notes

- Transport is a major revenue and parent-trust area; invest in notification quality and driver app reliability.
- Gender-aware rules matter in hostels and some transport arrangements; keep them configurable.
- Local mobile GPS trackers vary; define a generic ingestion contract and write adapters.
- Power cuts affect gate and library desks: allow offline operation with later sync.

## 8. Testing

- Unit: capacity checks, stock balance, fine calculation, wallet rules.
- Integration: transport allocation to fee line, library clearance, boarding event to notification, outpass lifecycle.
- Isolation: GPS ingestion cannot post to another school's vehicle; health and counselling visibility by role.
- Performance: GPS ingest at peak with thousands of vehicles; load on morning boarding scans.
- E2E: one flow per module.

## 9. Deliverables and definition of done (per slice)

- [ ] Module behind a plan-controlled feature flag.
- [ ] Links to fees, notifications and clearance in place.
- [ ] Role-specific screens tested with real operators.
- [ ] Audit, retention and encryption rules applied.
- [ ] Isolation suite extended and green.

## 10. Pitfalls

- Building every module before any school needs it.
- Letting counselling or safeguarding notes appear in generic student timelines.
- Storing unlimited GPS history.
- Manual double entry between operations and fees.

## 10. Multi-branch requirements (added)

- Vehicles, routes, hostels, library copies, stores, assets, visitors, gate passes, clinic visits and incidents belong to a branch.
- Shared library catalogue (titles) across branches with branch-owned copies and inter-branch loans if enabled.
- Stock transfers between branch stores are explicit movements.
- Health, counselling and safeguarding records stay under the strictest scope: branch plus role, with audited access.
- Pickup and gate verification use the branch of the child's enrolment.
