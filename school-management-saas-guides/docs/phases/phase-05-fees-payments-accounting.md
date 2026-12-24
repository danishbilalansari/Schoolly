# Phase 05: Fees, Payments and Accounting

**Goal:** accurate invoicing, collection through the channels parents actually use, reconciliation, and a ledger that the school's accountant trusts.
**Effort:** 8–10 weeks. **Feature IDs:** FEE-01..21, ACC-01..11, PLT-05 (your own subscription billing may be scheduled here or later), RPT (financial).
**Prerequisites:** Phases 01 to 03. Notification channels from Phase 06 for reminders (can start with SMS).

## 1. Objectives

- Flexible fee plans, bulk invoicing, family challans.
- Payment collection by counter, bank, 1Bill/1LINK, Raast QR, wallets and cards, with automatic matching.
- Concessions, late fees, refunds and credit notes with approvals.
- Double-entry accounting with period closing, and fee-rule compliance checks per province.

## 2. Data model

From the schema: `fee_heads`, `fee_plans`, `fee_plan_items`, `student_fee_plans`, `concessions`, `invoices`, `invoice_lines`, `payments`, `payment_allocations`, `refunds`, `accounts`, `journal_entries`, `journal_lines`, `budgets`, `expenses`, `vendors`.

Add: family accounts, challan batches, payment references (unique per invoice or family), payment notifications inbox (raw provider messages), reconciliation batches and items, cashier shifts and day-close, credit notes, approved-fee records, fee increase proposals, bank accounts, tax ledgers, accounting periods.

## 3. Backend guidelines

### Money rules
- Decimal arithmetic only; one rounding policy applied consistently, documented and tested.
- Invoices are immutable after issue. Corrections use credit notes or reversing entries. Never delete financial rows.
- Every payment has an idempotency key and, for gateways, the provider reference with a unique constraint (already in the schema).
- Allocations never exceed the payment or the invoice balance; enforce in the domain and with database checks.

### Fee engine
- Plans per year and class, with heads, amounts, due dates and installments. Student-specific overrides and concessions layered on top with validity dates.
- Bulk generation runs as a background job per class or batch with a preview step. It must be repeatable: re-running does not create duplicates (unique key on student, plan item and period).
- Billing-period validation: block or warn when billing periods fall outside configured rules (for example advance vacation-month fees where regulation forbids them).
- Late fees via scheduled job using configured grace and caps; produce explicit invoice lines.
- Fee increase control: store approved tuition per year; compare proposed increases to the configured limit; require an approval record before new rates apply to invoicing.
- Family view: combine siblings' dues into one challan while keeping per-child allocations.

### Payment channels
- **Counter:** cashier screen, receipt printing, day-open and day-close with variance recording.
- **1Bill/1LINK and Raast:** each invoice gets a unique payment reference. Build a bill-inquiry endpoint (returns amount due for a reference) and a payment-notification endpoint (confirms payment). Both must be authenticated per the provider's scheme, idempotent, fast and never expose other schools' data. Verify the exact message formats and onboarding steps with the aggregator you choose.
- **Wallets and cards:** integrate through an aggregator with a payment link or hosted checkout; verify webhook signatures; confirm amounts server-side; never trust the browser redirect.
- **Merchant model:** decide early whether each school owns its biller or merchant account (money goes straight to the school) or you collect and pay out. The second model has regulatory and accounting implications; get advice.
- Store raw provider messages in an inbox table before processing; process by a worker; failures go to an unmatched queue with an operator screen.
- Reconciliation: import bank or provider statements, match by reference and amount, flag differences.

### Refunds, concessions, approvals
- Concession and refund requests use the approval engine with amount thresholds; approved concessions apply from a date; refunds post reversing entries.

### Accounting
- Chart of accounts template for schools; cost centres by campus.
- Automatic journals from fees (receivable, income, cash or bank, concessions), refunds and later payroll and purchases.
- Posted entries immutable; reversal creates a mirror entry; the database trigger in the schema already enforces balance and immutability.
- Period close locks postings. Reopening needs privileged approval.
- Reports: trial balance, profit and loss, balance sheet, cashbook, aged receivables. Compute from ledger tables; reconcile to fee reports in automated tests.

### Reporting
- Daily collection, dues, defaulters, aging, concessions, head-wise and cashier-wise reports; scheduled exports; background generation for large schools.

## 4. Frontend guidelines

- Fee plan builder with preview of totals per class.
- Invoice generation wizard with dry run, count and total preview, and a progress screen.
- Cashier counter: search by name, admission number or reference; multi-invoice payment; quick receipt; keyboard-first; handles interruptions.
- Challan designer and bulk printing with QR codes.
- Defaulters console with reminder campaigns, filters and exclusion lists (for example families with approved plans).
- Reconciliation workspace with unmatched queue.
- Accounting screens: journals, ledgers, statements, period close.
- Parent payment pages belong to Phase 06 but reuse the same API.

## 5. Security and controls

- Separate permissions for viewing, collecting, refunding, discounting, closing day and posting journals.
- Segregation of duties: preparer is not approver for refunds, large concessions and payroll later.
- Audit every financial change; alert on unusual patterns (many refunds, back-dated entries).
- Provider credentials per school stored in the vault, not in plain database columns.
- Webhook endpoints: signature verification, replay protection, strict schema validation.

## 6. Pakistan notes

- Cash and bank-deposit collections remain important; keep counter workflows excellent.
- Family challans, multiple siblings and staff-child concessions are everyday needs.
- 1Bill/1LINK and Raast QR are the most common channels for parents; wallets (JazzCash, Easypaisa) and cards complement them. Plan integration lead times with aggregators and banks.
- Fee regulation differs by province and is evolving. In Sindh, increases above the permitted limit require prior approval and extra charges are restricted; Punjab's position is unsettled. Keep rules configurable and show approved fees prominently. Confirm current rules with counsel.
- Tax treatment of school income and of your own SaaS invoices (possible provincial service taxes) needs an accountant's input.

## 7. Testing

- Unit and property tests: allocation, rounding, late fee, concession stacking, balance never negative.
- Integration: duplicate payment notifications, out-of-order notifications, partial payment, refund, reversal, day-close.
- Reconciliation tests with synthetic bank files including mismatches.
- Isolation: a payment reference or notification for School A can never apply to School B; webhooks resolve school only from the invoice or reference.
- Performance: generate 100,000 invoices in the background within target; handle a deadline-day burst of payment notifications.
- Financial reconciliation tests: sum of invoices, payments and ledger agree for sample data.

## 8. Deliverables and definition of done

- [ ] Fee plans, invoicing and challans live in a pilot school.
- [ ] At least one bank or QR channel and one counter flow proven with real transactions.
- [ ] Unmatched payments queue and reconciliation usable by accountants.
- [ ] Ledger and statements agree with fee reports.
- [ ] Day-close, period-close and approval flows enforced.
- [ ] Financial audit review passed by an accountant.

## 9. Pitfalls

- Treating redirect callbacks as proof of payment.
- Editing issued invoices.
- Not designing for duplicate or late notifications.
- Hard-coding fee rules for one province.
- Generating invoices in the request thread.

## 10. Multi-branch requirements (added)

- Fee plans, invoices, payments and refunds carry the branch (BRN-09); school-wide plans act as defaults that branches can override.
- Cashier counters, day-open and day-close, and bank deposits are per branch; reconciliation reports per branch.
- Each branch can have its own biller or merchant reference prefix so payment notifications resolve to the right branch; the school remains the tenant.
- Branch cost centres in accounting (BRN-10): branch ledgers, school-wide consolidation, inter-branch journal entries, head-office entries with no branch.
- Branch accountants see only their branch; owners see consolidated statements. Use the branch reporting views (`v_branch_billing`, `v_branch_collections`).
- Fee-rule compliance (approved fees, increase limits) can differ by branch; keep the approved-fee record per branch.
