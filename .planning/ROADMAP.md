# Roadmap: Valt

## Milestones

- ✅ **v0.5 Asset Sold History** — Phases 29-31 (shipped 2026-07-14)
- ✅ **v0.6 Documentation Site Refresh** — Phases 32-38 (shipped 2026-07-17)
- ✅ **v0.7 Insights & Metrics Expansion** — Phases 39-43 (completed 2026-08-12)
- ⏸️ **v0.8 BTC Loan Simulator** — Phases 44-45 (paused 2026-10-26 — remaining phases removed, superseded by v0.10)
- ✅ **v0.9 Goal Transparency — Transaction Breakdown** — Phases 49-51 (shipped 2026-10-07)
- ✅ **v0.10 Wealth Snapshots** — Phase 52 (shipped 2026-11-21; UI plan 52-02 dropped)
- ✅ **v0.11 Documentation Site Sync** — Phase 54 (shipped 2026-10-30)
- ✅ **v0.12 Codebase Performance, Architecture & Readability Refactoring** — Phase 55 (completed 2026-11-23)
- ✅ **v0.13 Bitcoin 4-Year Cycle Spiral Chart** — Phase 56 (completed 2026-11-24)
- ✅ **v0.14 UI Look & Feel Overhaul** — Phase 57 (completed 2026-11-30)
- ✅ **v0.15 New Database Onboarding Wizard** — Phase 58 (executed 2026-12-09)
- ✅ **v0.16 Smart Liquidity Pool Assets** — Phase 59 (shipped 2026-12-18)
- ✅ **v0.17 Multi-DEX Liquidity Pool Support** — Phases 60–61 (shipped 2026-12-22)
- 🚧 **v0.18 Reports Live-Price & Data Freshness** — Phases 62–63 (in progress)
- ✅ **v0.19 Recurring Goals & Alerts Center** — Phases 65–67 (completed 2026-12-27)
- ✅ **v0.20 Complete MCP Server Coverage** — Phases 68–69 (completed 2026-12-28)

## Phases

<details>
<summary>✅ v0.5 Asset Sold History (Phases 29-31) — SHIPPED 2026-07-14</summary>

- [x] **Phase 29: Domain, Persistence, and Active-View Filtering** — 4/4 plans — completed 2026-07-13
- [x] **Phase 30: History UI and Details Reuse** — 3/3 plans — completed 2026-07-13
- [x] **Phase 31: MCP, Localization, Documentation, and Verification** — 5/5 plans — completed 2026-07-14

</details>

<details>
<summary>✅ v0.6 Documentation Site Refresh (Phases 32-38) — SHIPPED 2026-07-17</summary>

- [x] **Phase 32: Factual Fixes and Cross-Page Accuracy** — 2/2 plans — completed 2026-07-15
- [x] **Phase 33: Assets Page Rewrite** — 3/3 plans — completed 2026-07-15
- [x] **Phase 34: Reports Page Update** — 2/2 plans — completed 2026-07-15
- [x] **Phase 35: Goals Page Completion** — 3/3 plans — completed 2026-07-16
- [x] **Phase 36: Fixed Expenses Page Enhancement** — 2/2 plans — completed 2026-07-16
- [x] **Phase 37: MCP Server Page Update** — 2/2 plans — completed 2026-07-16
- [x] **Phase 38: Navigation, New Pages, and Quality Assurance** — 3/3 plans — completed 2026-07-17

_Full phase details are archived in `.planning/milestones/v0.6-ROADMAP.md`._

</details>

### ✅ v0.7 Insights & Metrics Expansion (Phases 39-43) — COMPLETED 2026-08-12

- [x] **Phase 39: Spending Analytics Reports & UI** — Savings rate, burn rate, and fixed vs variable ratio in the Reports tab (completed 2026-08-05)
  - [x] **Phase 40: BTC-Denominated Metrics Reports & UI** — Sats earned, sats spent (month + per category), and stack velocity
- [x] **Phase 41: Wealth & Performance Reports & UI** — Net worth CAGR, fiat vs BTC allocation, best/worst months, days under water (completed 2026-08-10)
- [x] **Phase 42: Loans & Leverage Reports & UI** — Interest/fees paid and liquidation-price distance trend
- [x] **Phase 43: MCP, Localization, Documentation & Verification** — Tool exposure, 3-language strings, module docs, end-to-end sign-off — completed 2026-08-12

### ⏸️ v0.8 BTC Loan Simulator (Phases 44-45) — PAUSED 2026-10-26

Phases 46-48 (Cost-Over-Time Schedule, Prefill from Existing BTC Loan Asset, MCP/L10N/Verification) were removed from the roadmap — the simulator core (44-45) shipped and remaining work is dropped in favor of v0.10.

- [x] **Phase 44: Core Loan Simulation Calculator** — Pure static interest engine in Valt.Core with act/365 parity against BtcLoanDetails (completed 2026-08-14)
- [x] **Phase 45: Simulator Modal UI (Inputs + Results Panel)** — LoanSimulator modal mirroring the Leverage Simulator with live recalc and fiat+sats results (completed 2026-08-21)

### ✅ v0.9 Goal Transparency — Transaction Breakdown (Phases 49-51) — SHIPPED 2026-10-07

- [x] **Phase 49: Goal Contributing-Transactions Query Backend** — App-layer query + DTO deriving each goal type's contributing transactions with running total, per progress strategy (completed 2026-10-06)
- [x] **Phase 50: Goal Summary Modal UI** — "View summary" right-click context menu on all goal entries + read-only transaction grid modal (completed 2026-10-06)
- [x] **Phase 51: MCP, Localization, Documentation & Verification** — Goal contributing-transactions MCP tool, 3-language strings, goals.md docs, end-to-end sign-off (completed 2026-10-07)

### ✅ v0.10 Wealth Snapshots (Phase 52) — COMPLETE

- [x] **Phase 52: Wealth Snapshots & Asset Totals in Monthly Reports** — Persist daily snapshots of Included-in-Wealth-Totals asset values and include asset totals in the Monthly Totals grid and chart using the latest snapshot available per period (backend + MCP shipped; 52-02 UI plan dropped 2026-11-21)
- [x] **Phase 53: Transaction Exclusion Flag for Reports & Goals** — Per-transaction "excluded" flag (checkbox in Transaction Editor right panel) that removes the transaction from all Reports and Goals calculations

### ✅ v0.11 Documentation Site Sync (Phase 54) — SHIPPED 2026-10-30

- [x] **Phase 54: Documentation Site Sync — Features Since July 2026** — Update the `../valt-docs` MkDocs site (pt-BR + en-US) to cover every user-facing feature shipped since the v0.6 docs refresh (2026-07-17): v0.7 reports/metrics, v0.8 BTC Loan Simulator, v0.9 Goal Summary, v0.10 Wealth Snapshots & Transaction Exclusion — completed 2026-10-30

### ✅ v0.12 Codebase Performance, Architecture & Readability Refactoring (Phase 55) — COMPLETED 2026-11-23

- [x] **Phase 55: Codebase Performance, Architecture & Readability Refactoring** — Comprehensive 6-plan optimization and refactoring across Valt.Core, Valt.App, Valt.Infra, and Valt.UI: correctness bug fixes, LiteDB query/index/batching optimizations, Core/App allocation & algorithmic improvements, UI memory leak & responsiveness fixes, CQRS architectural alignment, and code deduplication

### ✅ v0.13 Bitcoin 4-Year Cycle Spiral Chart (Phase 56) — COMPLETED 2026-11-24

- [x] **Phase 56: Bitcoin 4-Year Cycle Spiral Chart in Price History** — Add an interactive 4-year cycle logarithmic spiral chart to the Price History modal for BTC, with a chart mode toggle (Line Chart vs. 4-Year Cycle Spiral), radial year axes, log10 price rings ($0.001 to $1M), halving markers, and hover tooltips — completed 2026-11-24

### ✅ v0.14 UI Look & Feel Overhaul (Phase 57) — COMPLETED 2026-11-30

- [x] **Phase 57: UI Look & Feel Overhaul — Icons, Typography, Window Borders, Reports & Transactions Layout** — Comprehensive visual and ergonomic upgrade across Valt.UI: elevated window borders and title bar chrome, refined typography/spacing/input/DataGrid styles, Material Design icons on action and dialog buttons across tabs and modals, redesigned Transactions tab layout (wealth card, account list header/items, toolbar, right-hand Fixed Expenses & Goals panels), and elevated Reports tab data presentation (summary bar, KPI dashboard cards, chart framing, and Monthly Totals grid) — completed 2026-11-30

### ✅ v0.15 New Database Onboarding Wizard (Phase 58) — EXECUTED 2026-12-09

- [x] **Phase 58: New Database Onboarding Wizard** — Convert the single-screen Create New Database modal into a guided 3-step wizard (`Next → Next → Finish`) with rich explanatory descriptions per step: Step 1 (database file path & password), Step 2 (initial data language preselected from current app language), Step 3 (currency selector), then Finish.

## Phase Details

### Phase 39: Spending Analytics Reports & UI

**Goal**: Users can understand their spending behavior — how much they save, how fast they burn cash, and how rigid their expense structure is
**Depends on**: Nothing (first v0.7 phase)
**Requirements**: SPA-01, SPA-02, SPA-03
**Success Criteria** (what must be TRUE):

  1. User can view monthly savings rate ((income − expenses) / income) with a trend over time in the Reports tab
  2. User can view burn rate — average daily spend and projected month-end total compared against the median
  3. User can view the fixed vs variable expense ratio per month (FixedExpenses vs actual transactions)
  4. New panels render sensible zero/empty states when no transaction data exists for the period

**Plans**: 8/8 plans complete

**Wave 1**

- [x] 39-01-PLAN.md — Savings rate + burn rate query backend (SpendingAnalytics module, tests)

**Wave 2** *(blocked on Wave 1 completion)*

- [x] 39-02-PLAN.md — Fixed vs variable query backend (Paid-record join, tests)
- [x] 39-03-PLAN.md — Burn rate dashboard card UI (RowItem foreground, panel VM, wiring)

**Wave 3** *(blocked on Wave 2 completion)*

- [x] 39-04-PLAN.md — Savings rate + fixed/variable chart sections UI (chart-data classes, wiring, empty states)

**Gap Closure** *(completed 2026-08-05)*

- [x] 39-05-PLAN.md — Backend category filter persistence and query wiring
- [x] 39-06-PLAN.md — UI centralized category filter button and wiring
- [x] 39-07-PLAN.md — Adjust filter placement and extend to Statistics dashboard
- [x] 39-08-PLAN.md — Migrate legacy Statistics excluded-category settings to centralized filter

**UI hint**: yes

### Phase 40: BTC-Denominated Metrics Reports & UI

**Goal**: Users can see their income and spending denominated in sats, including how fast their stack is growing
**Depends on**: Phase 39
**Requirements**: BTC-01, BTC-02, BTC-03
**Success Criteria** (what must be TRUE):

  1. User can view sats earned per month, with income converted at receipt-date rates
  2. User can view sats spent per month and broken down per category
  3. User can view stack velocity — net sats accumulated per month — as a trend chart
  4. Metrics honor the existing Reports tab filters (date range, accounts, categories)

**Plans**: 4/4 plans executed

- [x] 40-03-PLAN.md

**Wave 1**

- [x] 40-01-PLAN.md — BTC-denominated metrics backend and Reports-tab UI (tracer slice)

**Wave 2** *(blocked on Wave 1 completion)*

- [x] 40-02-PLAN.md — Sats spent per category breakdown and comprehensive tests

**Gap Closure**

- [x] 40-04-PLAN.md — Wire account filter to BTC metrics and fix category empty state

**UI hint**: yes

### Phase 41: Wealth & Performance Reports & UI

**Goal**: Users can evaluate their long-term wealth performance in both fiat and BTC terms
**Depends on**: Phase 39
**Requirements**: WLT-01, WLT-02, WLT-03, WLT-04
**Success Criteria** (what must be TRUE):

  1. User can view net worth CAGR / compound growth in fiat and BTC terms
  2. User can view fiat vs BTC allocation % over time
  3. User can view best and worst months ranked by wealth delta
  4. User can view days under water (time since the all-time high)

**Plans**: 1/1 plans executed
**UI hint**: yes

**Wave 1**

- [x] 41-01-PLAN.md — Days under water: asset-aware ATH report and dashboard row

### Phase 42: Loans & Leverage Reports & UI

**Goal**: Users can see the true cost and evolving risk of their BTC-backed loans
**Depends on**: Phase 39
**Requirements**: LON-01, LON-02
**Success Criteria** (what must be TRUE):

  1. User can view total interest/fees paid with a per-month breakdown derived from the loan state timeline
  2. User can view the liquidation-price distance trend over time
  3. Loan panels appear only when the user has active BTC-backed loans, consistent with the existing conditional dashboard panels

**Plans**: 4/4 plans complete
**UI hint**: yes

**Wave 1**

- [x] 42-01-PLAN.md — End-to-end Loans & Leverage Reports section (backend + UI tracer)

**Wave 2** *(blocked on Wave 1 completion)*

- [x] 42-02-PLAN.md — Backend tests and edge-case hardening
- [x] 42-03-PLAN.md — ViewModel tests and full-suite verification

**Gap Closure** *(completed 2026-08-12)*

- [x] 42-04-PLAN.md — Fix monthly cost compounding bug and add regression test

### Phase 43: MCP, Localization, Documentation & Verification

**Goal**: The new v0.7 metrics are AI-accessible, fully localized, documented, and verified end-to-end
**Depends on**: Phases 39, 40, 41, 42
**Requirements**: None (cross-cutting milestone completion phase)
**Success Criteria** (what must be TRUE):

  1. AI assistant can query each new v0.7 metric through MCP report tools
  2. All new user-facing strings are available in English, Portuguese (pt-BR), and Spanish
  3. `.claude/docs/reports.md` documents the new reports, UI panels, and MCP tools
  4. Full test suite is green and every new Reports tab panel is verified end-to-end with real data

**Plans**: 5/5 plans complete

**Wave 1**

- [x] 43-01-PLAN.md — Tracer: Spending Analytics MCP tool + localization + docs

**Wave 2** *(blocked on Wave 1 completion)*

- [x] 43-02-PLAN.md — Remaining MCP tools (BTC metrics, loan reports, wealth performance)
- [x] 43-03-PLAN.md — Complete pt-BR/es localization and regenerate Designer.cs

**Wave 3** *(blocked on Wave 2 completion)*

- [x] 43-04-PLAN.md — Complete reports.md documentation for all v0.7 categories
- [x] 43-05-PLAN.md — Full test suite green + end-to-end UI verification

### Phase 44: Core Loan Simulation Calculator

**Goal**: A pure, fully-tested interest engine exists in Valt.Core that produces numbers identical to the app's tracked-loan math
**Depends on**: Nothing (first v0.8 phase)
**Requirements**: SIM-03, SIM-04
**Success Criteria** (what must be TRUE):

  1. `BtcLoanSimulationCalculator` computes total to repay (principal + interest + fees) and an interest/fees breakdown for both simple and compound interest modes
  2. Simple-interest mode matches `BtcLoanDetails.CalculateAccruedInterest()` byte-for-byte (act/365, decimal, 2dp rounding), proven by a parity test
  3. Compound-interest mode accrues on an explicitly documented frequency, with totals that exactly equal the sum of generated schedule rows
  4. The calculator derives the liquidation BTC price from liquidation LTV and total debt, and the effective fee-inclusive APR
  5. Edge cases (end ≤ start date, same-day loan, leap-year spans) are covered by unit tests with no database or DI required

**Plans**: 1/1 plans executed

- [x] 44-01-PLAN.md

### Phase 45: Simulator Modal UI (Inputs + Results Panel)

**Goal**: Users can open the BTC Loan Simulator from the Tools menu, enter loan parameters, and immediately see the full cost and risk picture in fiat and sats
**Depends on**: Phase 44
**Requirements**: SIM-01, SIM-02, SIM-05, SIM-06, SIM-07, SIM-08, SIM-09
**Success Criteria** (what must be TRUE):

  1. User can open the Loan Simulator modal from the Tools menu and input collateral (BTC), amount taken, liquidation LTV, start date, interest rate, fees, and end date, choosing simple or compound interest mode
  2. Results recalculate live as any input changes, mirroring the Leverage Simulator behavior
  3. User can view total to repay (principal + interest + fees) with an interest/fees breakdown, plus the liquidation BTC price and the effective fee-inclusive APR
  4. User can view all result values in fiat and sats, converted at the current live BTC price from `RatesState`, with a visible conversion-basis label (sats hidden when no price is available)
  5. User can view distance to liquidation versus the current live BTC price, and switch the display currency via the selector

**Plans**: 2 plans

**Wave 1**

- [x] 45-01-PLAN.md — Modal shell, ViewModel, live recalc, DI registration, and Tools menu wiring

**Wave 2** *(blocked on Wave 1 completion)*

- [x] 45-02-PLAN.md — SIM-08/SIM-09 tests, edge cases, and human visual sign-off

**UI hint**: yes

### Phase 49: Goal Contributing-Transactions Query Backend

**Goal**: An App-layer query exposes exactly which transactions feed any goal's total calculation, with a running total that reconciles with the goal's displayed progress
**Depends on**: Nothing (first v0.9 phase)
**Requirements**: GOL-05, GOL-06, GOL-07
**Success Criteria** (what must be TRUE):

  1. A query in `Valt.App/Modules/Goals/Queries/` returns, for any goal of any type (all current goal progress strategies), the ordered set of transactions contributing to that goal's total calculation
  2. Each returned row carries date, description, account, category, and amount in fiat and sats (converted at the transaction-date rate, consistent with existing goal progress calculations)
  3. Each returned row carries a running total accumulated in the same order and semantics as the goal's progress calculation, so the final row's running total exactly reconciles with the goal's currently displayed progress amount
  4. Adding/removing a contributing transaction changes the query result set and final running total accordingly — proven by handler unit tests per goal type, with no UI or database beyond the `DatabaseTest` base

**Plans**: 3/3 plans executed

**Wave 1**

- [x] 49-01-PLAN.md — Tracer: SpendingLimit contributing-transactions slice end-to-end (App DTOs + query + handler, Infra service + reader row methods + calculator default/override, DI, reconciliation harness)

**Wave 2** *(blocked on Wave 1 completion)*

- [x] 49-02-PLAN.md — Reader-backed strategies: IncomeFiat, SaveFiat, ReduceExpenseCategory, SavingsRate (GetIncomeRows, drift-proof aggregates, per-strategy fixtures)

**Wave 3** *(blocked on Wave 2 completion)*

- [x] 49-03-PLAN.md — Direct-DB strategies: StackBitcoin, IncomeBtc, Dca, BitcoinHodl + cross-cutting fixtures (sats-only rows, same-day ordering) + full-suite phase gate

### Phase 50: Goal Summary Modal UI

**Goal**: Users can right-click any goal entry and inspect the full transaction breakdown behind its number in a read-only modal
**Depends on**: Phase 49
**Requirements**: GOL-03, GOL-04
**Success Criteria** (what must be TRUE):

  1. User can right-click any goal entry in the Goals section (Transactions tab) — for every goal type — and select "View summary" from the context menu
  2. A modal opens showing a read-only grid of all transactions contributing to the selected goal's total calculation
  3. The grid shows per transaction: date, description, account, category, and amount in fiat and sats, plus a running-total column whose final row matches the goal's displayed progress
  4. Modal follows project conventions: `SystemDecorations="None"` with custom title bar, MinWidth/MinHeight set from design dimensions, localized title, and a graceful empty state when the goal has no contributing transactions

**Plans**: 3/3 plans executed

**Wave 1**

- [x] 50-01-PLAN.md — "View summary" tracer end-to-end: context menu item, ViewSummaryCommand, GoalSummary modal (view/code-behind/VM) with per-unit running-total formatting, gating, empty state, DI + en localization
- [x] 50-02-PLAN.md — UI-SPEC header strip (goal identity, period, focal total) + human visual sign-off incl. 720px truncation backstop

**Wave 2** *(blocked on Wave 1 completion)*

- [x] 50-03-PLAN.md — ViewSummary/CanViewSummary/SummaryStrategyUnit tests + GoalSummaryViewModel projection tests + full-suite phase gate

**UI hint**: yes

### Phase 51: MCP, Localization, Documentation & Verification

**Goal**: The goal summary feature is AI-accessible, fully localized, documented, and verified end-to-end
**Depends on**: Phases 49, 50
**Requirements**: GOL-08, GOL-09, GOL-10
**Success Criteria** (what must be TRUE):

  1. AI assistant can query a goal's contributing transactions (date, description, account, category, fiat + sats, running total) via a new MCP tool in `GoalTools`, with services forwarded per the MCP impact checklist
  2. All new user-facing strings (context menu item, modal title, column headers, empty state) are available in English, Portuguese (pt-BR), and Spanish, with `language.Designer.cs` regenerated
  3. `.claude/docs/goals.md` documents the goal summary feature: the "View summary" flow, the App-layer query and its per-strategy derivation, and the new MCP tool
  4. Full test suite is green and the feature is verified end-to-end: right-click a goal of each major type, confirm grid contents and final running total match the goal's progress, and confirm the MCP tool returns identical data

**Plans**: 5/5 plans executed

**Wave 1**

- [x] 51-01-PLAN.md — Tracer: GetGoalContributingTransactions MCP tool + MCP-owned DTOs + DI forwarding verification (GOL-08)
- [x] 51-02-PLAN.md — pt-BR + es translations of the 12 GoalSummary keys + tri-locale parity gate (GOL-09)

**Wave 2** *(blocked on Wave 1 completion)*

- [x] 51-03-PLAN.md — GoalToolsTests integration fixture: App-query data parity + NetWorthBtc Supported=false + full-suite gate (GOL-08)
- [x] 51-04-PLAN.md — goals.md Goal Summary documentation: flow, query contract, MCP tool (GOL-10)

**Wave 3** *(blocked on Wave 2 completion)*

- [x] 51-05-PLAN.md — Aggregate phase gates + requirement flips + human end-to-end sign-off (GOL-08, GOL-09, GOL-10)

### Phase 52: Wealth Snapshots & Asset Totals in Monthly Reports

**Goal**: The system persists a daily snapshot of the current asset wealth totals (the same value shown as "Assets Total" in the Transactions tab top bar, considering only assets marked Included in Wealth Totals) and the Monthly Totals grid and chart include asset totals for each period using the latest snapshot available on or before that period
**Depends on**: Nothing (first v0.10 phase)
**Requirements**: TBD
**Success Criteria** (what must be TRUE):

  1. A snapshot of the current Included-in-Wealth-Totals asset value is stored in the database with its datetime each time the totals are refreshed
  2. The database can hold multiple snapshots but at most one snapshot per day — when totals update on the same day, the existing snapshot for that day is overwritten, not duplicated
  3. The Monthly Totals grid includes an asset-totals column/row derived from snapshots, and the Monthly Totals chart includes asset totals, each using the latest snapshot available on or before the end of that period (e.g., data only for Oct 10 → all of October uses the Oct 10 snapshot)
  4. Any message on the Monthly Totals panel stating that totals exclude assets is updated to state that totals include assets based on the latest available data for that range

**Plans**: 2/2 plans executed (52-02 UI dropped 2026-11-21)

**Wave 1**

- [x] 52-01-PLAN.md — Tracer: snapshot persistence (entity, collection, repository) + WealthSnapshotJob (1/day upsert) + Monthly Totals report join (latest snapshot ≤ period end) with full test coverage (SC-1, SC-2, SC-3 backend)

**Wave 2** *(blocked on Wave 1 completion)*

- [x] 52-03-PLAN.md — MCP parity for GetMonthlyTotals asset totals + DI resolution check + full-suite phase gate (SC-3 MCP)

_Note: 52-02 (UI: assets grid column + Monthly Totals chart with assets series) was discarded 2026-11-21 as a future plan — see `.planning/research/NEW-FEATURES.md`._

**UI hint**: yes

## Progress

| Phase | Milestone | Plans Complete | Status | Completed |
|-------|-----------|----------------|--------|-----------|
| 29. Domain, Persistence, and Active-View Filtering | v0.5 | 4/4 | Complete | 2026-07-13 |
| 30. History UI and Details Reuse | v0.5 | 3/3 | Complete | 2026-07-13 |
| 31. MCP, Localization, Documentation, and Verification | v0.5 | 5/5 | Complete | 2026-07-14 |
| 32. Factual Fixes and Cross-Page Accuracy | v0.6 | 2/2 | Complete | 2026-07-15 |
| 33. Assets Page Rewrite | v0.6 | 3/3 | Complete | 2026-07-15 |
| 34. Reports Page Update | v0.6 | 2/2 | Complete | 2026-07-15 |
| 35. Goals Page Completion | v0.6 | 3/3 | Complete | 2026-07-16 |
| 36. Fixed Expenses Page Enhancement | v0.6 | 2/2 | Complete | 2026-07-16 |
| 37. MCP Server Page Update | v0.6 | 2/2 | Complete | 2026-07-16 |
| 38. Navigation, New Pages, and Quality Assurance | v0.6 | 3/3 | Complete | 2026-07-17 |
| 39. Spending Analytics Reports & UI | v0.7 | 4/4 | Complete    | 2026-08-05 |
| 40. BTC-Denominated Metrics Reports & UI | v0.7 | 4/4 | Complete    | 2026-08-06 |
| 41. Wealth & Performance Reports & UI | v0.7 | 1/1 | Complete    | 2026-08-10 |
| 42. Loans & Leverage Reports & UI | v0.7 | 4/4 | Complete    | 2026-08-12 |
| 43. MCP, Localization, Documentation & Verification | v0.7 | 5/5 | Complete | 2026-08-12 |
| 44. Core Loan Simulation Calculator | v0.8 | 1/1 | Complete    | 2026-08-14 |
| 45. Simulator Modal UI (Inputs + Results Panel) | v0.8 | 2/2 | Complete    | 2026-08-21 |
| 49. Goal Contributing-Transactions Query Backend | v0.9 | 3/3 | Complete    | 2026-10-06 |
| 50. Goal Summary Modal UI | v0.9 | 3/3 | Complete    | 2026-10-06 |
| 51. MCP, Localization, Documentation & Verification | v0.9 | 5/5 | Complete    | 2026-10-07 |
| 52. Wealth Snapshots & Asset Totals in Monthly Reports | v0.10 | 2/2 | Complete | 2026-11-21 |
| 54. Documentation Site Sync — Features Since July 2026 | v0.11 | 6/6 | Complete | 2026-10-30 |
| 55. Codebase Performance, Architecture & Readability Refactoring | v0.12 | 6/6 | Complete | 2026-11-23 |
| 56. Bitcoin 4-Year Cycle Spiral Chart in Price History | v0.13 | 1/1 | Complete | 2026-11-24 |
| 57. UI Look & Feel Overhaul — Icons, Typography, Window Borders, Reports & Transactions Layout | v0.14 | 4/4 | Complete | 2026-11-30 |

**Total phases:** 22 (20 complete, 0 active, 2 removed/paused)  
**v0.8 plans:** 3/3 executed (phases 46-48 removed 2026-10-26)  
**v0.8 requirements:** SIM-01..SIM-13 (SIM-10..SIM-13 dropped with phases 46-48)  
**v0.9 plans:** 11/11 executed (roadmap defined 2026-10-06)  
**v0.9 requirements:** 8/8 mapped (GOL-03..GOL-10)  
**v0.10 plans:** 2/2 executed (52-02 UI dropped 2026-11-21; phase 52 complete)  
**v0.10 requirements:** TBD

### Phase 53: Transaction Exclusion Flag for Reports & Goals

**Goal**: Users can flag any transaction as "excluded" so wealth transfers that merely move value between an account and a tracked asset (e.g., moving exchange fiat into a long/short position registered in the Assets tab) are not counted as income/expense by Reports and Goals calculations; the flag is set via a checkbox in the Transaction Editor's right panel
**Requirements**: TBD
**Depends on:** Phase 52
**Plans:** 6/6 plans executed

- [x] 53-05-PLAN.md
- [x] 53-06-PLAN.md

**Wave 1**

- [x] 53-01-PLAN.md — Tracer: IsExcluded domain flag + LiteDB additive field (no migration) + 12 mapping sites + CQRS/DTO surface + MonthlyTotalsReport income/expense filter with round-trip and legacy-doc tests
- [x] 53-02-PLAN.md — Remaining report calculators (Statistics, Expenses/IncomeByCategory, SpendingEvolution, FixedVsVariable) + report-provider cache invalidation on save/delete (Pitfall 1)

**Wave 2** *(blocked on Wave 1 completion)*

- [x] 53-03-PLAN.md — Goals filtering: GoalTransactionReader single query point + 4 direct-DB calculators (both paired methods) + reconciliation tests

**Wave 3** *(blocked on Wave 2 completion)*

- [x] 53-04-PLAN.md — UI checkbox + trilingual localization + MCP surface (excluded param + SetTransactionExcluded tool) + docs + full-suite gate + human visual sign-off

### Phase 54: Documentation Site Sync — Features Since July 2026

**Goal**: The `../valt-docs` MkDocs site (pt-BR default + en-US `.en.md` variants) documents every user-facing feature shipped since the v0.6 documentation refresh (last docs commit 2026-07-17), so the public documentation matches the application as of v0.10
**Depends on**: Phase 52 (Wealth Snapshots backend already executed; 52-02 UI plan may land in parallel — document current behavior and note pending UI where applicable)
**Requirements**: TBD
**Success Criteria** (what must be TRUE):

  1. A gap analysis lists every user-facing feature shipped since 2026-07-17 (v0.7 spending/BTC/wealth/loans reports, v0.8 BTC Loan Simulator, v0.9 Goal Summary modal, v0.10 wealth snapshots + asset totals in Monthly Totals + transaction exclusion flag) with each item marked as covered/missing in the current docs site
  2. The Reports page (`funcionalidades/relatorios`) documents all SHIPPED v0.7 panels (burn rate, fixed vs variable, sats earned/spent, stack velocity, days under water, loans & leverage) and the v0.10 asset totals in the Monthly Totals grid/chart — in both pt-BR and en-US (locked decision: never-shipped metrics — savings-rate panel, net worth CAGR, fiat vs BTC allocation, best/worst months — are NOT documented)
  3. The Transactions page documents the per-transaction "excluded" flag; the Goals page documents the "View summary" transaction breakdown modal; the Assets page documents DB persistence and inclusion in wealth/monthly totals — in both pt-BR and en-US
  4. The BTC Loan Simulator is documented (new page or Tools section), and the MCP Server page lists the new tools (v0.7 report tools, goal contributing-transactions, SetTransactionExcluded, monthly-totals asset parity) — in both pt-BR and en-US
  5. The site builds cleanly with `mkdocs build`, nav covers any new pages, and both language variants of every touched page are updated together (no pt/en drift)

**Plans**: 6/6 plans executed

**Wave 1**

- [x] 54-01-PLAN.md — Tracer: Reports page rewrite pt+en (stale-claim fixes, centralized filter, all shipped v0.7 panels, v0.10 Monthly Totals asset totals) — SC-2

**Wave 2** *(blocked on Wave 1 completion)*

- [x] 54-02-PLAN.md — Transactions exclusion-flag section + Goals View-summary subsection, pt+en — SC-3
- [x] 54-03-PLAN.md — Assets daily-wealth-snapshots subsection + Reports cross-reference, pt+en — SC-3
- [x] 54-04-PLAN.md — New BTC Loan Simulator page pt+en + 3-point nav registration + Reports cross-links — SC-4
- [x] 54-05-PLAN.md — MCP Server tool-catalog sync (7 new tools, excluded param, asset totals, count fix), pt+en — SC-4

**Wave 3** *(blocked on Wave 2 completion)*

- [x] 54-06-PLAN.md — QA gate: full-site automated battery (build/parity/presence/stale/nav/D-01) + human visual & factual sign-off — SC-1, SC-5

### Phase 55: Codebase Performance, Architecture & Readability Refactoring

**Goal**: Eliminate correctness bugs, database full-table scans and N+1 bottlenecks, domain/dispatcher memory allocations, UI resource leaks and redundant refreshes, CQRS layer bypasses, and duplicated report/handler/chart code across Valt.Core, Valt.App, Valt.Infra, and Valt.UI while keeping the full test suite green
**Depends on**: Phase 54
**Requirements**: TBD
**Success Criteria** (what must be TRUE):

  1. **Correctness & Bug Fixes (Plan 55-01)**: `TransactionTermService.RemoveEntry` persists decremented counts (`Update(entry)`); `McpServerService.ForwardServicesFromMainApp` forwards `IAssetPriceProviderSelector`; `AvgPriceProfile.AddLine` honors explicit `displayOrder` and returns the created `AvgPriceLine` (eliminating `HashSet.Last()` reliance in `AddLineHandler` and preserving order in `EditLineHandler`); `AvgPriceRepository.GetAvgPriceProfilesAsync` handles profiles with zero lines without `KeyNotFoundException`; `CoinGeckoRateLimiter.WaitAsync` serializes concurrent callers without race conditions; duplicate `TransactionTermService` singleton registration in `Valt.Infra/Extensions.cs` is consolidated.
  2. **Core & App Performance & Allocations (Plan 55-02)**: `FiatCurrency` caches all 33 currency instances as `static readonly` and uses a case-insensitive lookup dictionary; `FifoCalculationStrategy` avoids $O(N^2)$ queue reallocations on partial sells and maintains running totals incrementally; `BtcLoanDetails` caches/indexes `GetEffectiveSnapshot()` in $O(1)$; `CommandDispatcher`, `QueryDispatcher`, and `NotificationPublisher` avoid per-call reflection `MethodInfo.Invoke` boxing/array allocations; domain time calculations (`Asset`, `BtcLoanDetails`, `BtcLendingDetails`) support deterministic time or clean clock usage.
  3. **Database, LiteDB Indexing, Batching & Report Performance (Plan 55-03)**: Price and local database queries (`NetWorthBtcProgressCalculator`, `PriceDatabaseRatesProvider`, `FiatHistoryUpdaterJob`, `CategoryQueries`, `AssetQueries`) use indexed queries instead of full-table `.FindAll()` scans; missing LiteDB indexes (`IsExcluded`, `IsSold`, `StateId`) are added; N+1 loops in `TransactionRepository.GetTransactionsByIdsAsync`, `TransactionAutoSatAmountCalculator`, `AccountQueries`/`AccountTotalsCalculator`, `LoanReportsQueries`, and `GoalTransactionReader` are batched/deduplicated; `AssetDetailsSerializer.DeserializeBtcLoan` parses JSON in a single pass; `ExpensesByCategoryReport` and `IncomeByCategoryReport` pre-materialize filter `HashSet`s outside inner loops; per-row `LogInformation` calls inside historical crawler loops are downgraded or summarized.
  4. **UI Memory Leaks, Resource Disposal & Responsiveness (Plan 55-04)**: `ValtBaseWindow` disposes `DataContext as IDisposable` on close; `GoalsPanelViewModel` disposes old `GoalEntryViewModel` timers before clearing; `AssetsViewModel` and `AvgPriceViewModel` unregister all `WeakReferenceMessenger` subscriptions on dispose; `MainViewModel.UpdatePepeImage` disposes previous `Bitmap` and asset `Stream`; chart data classes properly dispose SkiaSharp paints and reuse static `SKTypeface` / palette paints in `PointMeasured`; `AssetsViewModel.OnRatesStatePropertyChanged` filters property changes to prevent 4x reload storms every 30s; startup/filter duplicate fetches and un-debounced transaction search are eliminated; synchronous UI-thread DB/file loads and per-item `ObservableCollection.Add` loops in charts/lists are replaced with async loading and batch updates (`AddRange` / collection replacement); `IconMapLoader` uses `System.Threading.Lock`.
  5. **CQRS Architectural Alignment (Plan 55-05)**: ViewModels (`ManageAccountGroupViewModel`, `ManageAssetGroupViewModel`, `FixedExpensesPanelViewModel`, `FixedExpenseOverviewViewModel`, `AvgPriceViewModel`, `PriceHistoryViewModel`, `SettingsViewModel`, `ChangePasswordViewModel`, `ReportsViewModel`, `SpendingEvolutionViewModel`) dispatch through `Valt.App` (`ICommandDispatcher` / `IQueryDispatcher`) instead of injecting `ILocalDatabase`, `IPriceDatabase`, or repositories directly; `IAvgPriceTotalizer` DTOs move out of `Valt.Core` into `Valt.App`; MCP `ReportTools` honors configured category exclusions for parity with the UI.
  6. **Code Deduplication & Readability Refactoring (Plan 55-06)**: Near-identical `ExpensesByCategoryReport` / `IncomeByCategoryReport` (Infra) and `ExpensesByCategoryChartData` / `IncomeByCategoryChartData` (UI) share common base/helper implementations; dual-axis line charts (`WealthOverviewChartData`, `SpendingEvolutionChartData`) inherit from `ReportChartDataBase`; duplicated handler/validator logic in `AddTransactionHandler`/`EditTransactionHandler`, `CreateGoalHandler`/`EditGoalHandler`, `CreateFixedExpenseHandler`/`EditFixedExpenseHandler`, and `ConfigurationManager` CSV list helpers is extracted into shared components; full test suite passes (`dotnet test`).

**Plans**: 6/6 plans executed
**Wave 1**
- [x] 55-01-PLAN.md — Correctness & subtle bug fixes: TransactionTermService.RemoveEntry update, McpServerService IAssetPriceProviderSelector forwarding, AvgPriceProfile.AddLine order/return value, AvgPriceRepository empty-profile handling, CoinGeckoRateLimiter race condition fix, and duplicate singleton consolidation
- [x] 55-02-PLAN.md — Core & App layer allocations and algorithmic performance: FiatCurrency static instance caching, FifoCalculationStrategy O(1) lot updates & running totals, BtcLoanDetails O(1) effective snapshot, reflection-free CQRS dispatchers & NotificationPublisher, IReadOnlyDictionary validation results

**Wave 2** *(blocked on Wave 1 completion)*
- [x] 55-03-PLAN.md — LiteDB queries, indexing, N+1 batching & report performance: indexed price/entity queries, missing LiteDB indexes (IsExcluded, IsSold, StateId), batch fixed-expense lookup, single-pass BtcLoan JSON deserialization, pre-materialized report filter HashSets, summary crawler logging
- [x] 55-04-PLAN.md — UI memory leaks, resource disposal & responsiveness: ValtBaseWindow DataContext disposal, GoalEntryViewModel timer disposal, messenger unregistration, Pepe bitmap/stream disposal, SkiaSharp paint/typeface reuse & disposal, AssetsViewModel rate-change filter, CheckboxListSelector & AvaloniaList.AddRange batching, search debounce, System.Threading.Lock

**Wave 3** *(blocked on Wave 2 completion)*
- [x] 55-05-PLAN.md — CQRS architectural alignment across UI, App & MCP: migrate ManageAccountGroup, ManageAssetGroup, AvgPrice, FixedExpensesPanel, FixedExpenseOverview, Reports, and SpendingEvolution ViewModels to ICommandDispatcher/IQueryDispatcher, and align MCP ReportTools category exclusions & AssetsTotalFiat
- [x] 55-06-PLAN.md — Code deduplication & readability refactoring: shared CategoryBreakdownCalculator, CategoryBarChartDataBase, ReportChartDataBase inheritance, TransactionCommandHelper, GoalTypeBuilder, FixedExpenseRangeBuilder, FixedExpenseRepository null-safe lookup, and ConfigurationManager CSV helpers

### Phase 56: Bitcoin 4-Year Cycle Spiral Chart in Price History

**Goal**: Users can visualize Bitcoin's full historical price trajectory on a 4-year halving cycle logarithmic spiral chart inside the Price History window (inspired by Rational Root / BitcoinStrategyPlatform.com), toggling seamlessly between the standard 5-year Cartesian line chart and the 4-year cycle spiral chart when BTC is selected
**Depends on**: Phase 55
**Requirements**: TBD
**Success Criteria** (what must be TRUE):

  1. When BTC is selected in the Price History modal, the user can toggle between the standard Line Chart view and the 4-Year Cycle Spiral Chart view (when a fiat currency is selected, only the standard Line Chart view is shown).
  2. The 4-Year Cycle Spiral Chart plots the full available BTC historical price dataset in polar coordinates where one full $360^\circ$ clockwise rotation equals 4 years (1461 days): top ($12\text{ o'clock}$) corresponds to `'09, '13, '17, '21, '25`, right ($3\text{ o'clock}$) to `'10, '14, '18, '22, '26`, bottom ($6\text{ o'clock}$) to `'11, '15, '19, '23, '27`, and left ($9\text{ o'clock}$) to `'12, '16, '20, '24, '28`, with 8 radial spoke lines (every $45^\circ$ / 6 months).
  3. Radial distance maps price on a base-10 logarithmic scale with concentric circular grid rings and labels from `$0.001` (`$0.001, $0.01, $0.1, $1, $10, $100, $1000, $10k, $100k, $1M`), drawing the continuous BTC price spiral trajectory in Bitcoin orange.
  4. Bitcoin halving dates (2012-11-28, 2016-07-09, 2020-05-11, 2024-04-20) and/or genesis/cycle milestones are visually marked on the spiral, and hovering over the spiral displays a tooltip with the nearest data point's exact date, USD price, and cycle year.
  5. All new UI labels/tooltips are localized in English (`language.resx`), Portuguese (`language.pt-BR.resx`), and Spanish (`language.es.resx`), unit tests cover the polar/logarithmic coordinate math and ViewModel state, and `dotnet test` passes.

**Plans**: 1/1 plans executed
- [x] 56-01-PLAN.md — Pure 4-year cycle polar/log10 spiral calculator, custom Avalonia spiral chart control with halving markers & hover tooltips, PriceHistoryView/ViewModel mode toggle, trilingual localization, and NUnit tests (SC-1..SC-5 / D-01..D-05)

**UI hint**: yes

### Phase 57: UI Look & Feel Overhaul — Icons, Typography, Window Borders, Reports & Transactions Layout

**Goal**: Elevate the visual polish, hierarchy, and ergonomics of Valt across the desktop application — refining window borders and custom title bars, upgrading global typography/spacing/control styles, adding Material Design icons to action and modal buttons, modernizing the Transactions tab 3-column layout, and improving data presentation and visual hierarchy on the Reports tab
**Depends on**: Phase 56
**Requirements**: TBD
**Success Criteria** (what must be TRUE):

  1. **Window Borders & Custom Title Bar Chrome**: Main window and all chromeless modal windows (`WindowDecorations="None"` / `BorderOnly`) have a crisp, high-contrast outer frame (`Window` and `Border.modal-container` / root `Window > Border`) with subtle accent/surface border distinction, a refined `CustomTitleBar` (32px height, balanced title typography, modern window control buttons with hover states, and clean bottom separator), and all modals preserve their `MinWidth`/`MinHeight` invariants.
  2. **Global Typography, Spacing, Borders & Controls (`DefaultStyles.axaml` & `CustomResources.axaml`)**: Button styles (primary, secondary, delete, text-and-icon, panel-header-icon, tab), input controls (`TextBox`, `ComboBox`, `AutoCompleteBox`, `NumericUpDown`, `CalendarDatePicker`, `DateCalendarSelector`), `DataGrid` headers/rows/cells, `ListBox` items, `Expander` sections, and card containers (`Border.card`, `Border.form-fields-area`, `Border.form-section`) feature cohesive corner radii (6px cards/containers, 4px inputs/buttons), consistent padding, improved visual contrast, and tabular numeric readability (`Geist` for UI labels/prose, `GeistMono` for amounts, dates, and financial metrics).
  3. **Action & Dialog Buttons with Material Design Icons**: Primary and secondary action buttons across main tabs (`TransactionsListView`, `ReportsView`, `AvgPriceView`, `AssetsView`) and modal dialog footers/toolbars (`TransactionEditorView`, `ManageAccountView`, `ManageAccountGroupView`, `ManageCategoriesView`, `ManageGoalView`, `FixedExpenseEditorView`, `ManageFixedExpensesView`, `AvgPriceLineEditorView`, `ManageAvgPriceProfilesView`, `ManageAssetView`, `ManageAssetGroupView`, `ManageAssetGroupsListView`, `SettingsView`, `FixedPriceConfigView`, `SimulatedPricesConfigView`, `ReportsCategoryFilterConfigView`, `SpendingEvolutionView`, `BtcLoanSimulatorView`, `LeverageSimulatorView`, `ConversionCalculatorView`, `PriceHistoryView`, `GoalSummaryView`, `SoldAssetHistoryView`, `ImportWizardView`, etc.) pair their localized text labels with valid Material Design icons from `MaterialSymbolsOutlined-map.json` using a consistent icon+label button pattern while preserving all `Command`, `IsDefault`, `IsCancel`, `TabIndex`, and `AutomationProperties` bindings.
  4. **Transactions Tab Layout & Visual Hierarchy**: The 3-column Transactions view (`TransactionsView`, `TransactionListView`, `AccountItemControl`, `FixedExpensesPanelView`, `GoalsPanelView`) has aligned top spacing, an upgraded Total Wealth summary card with clear visual separation between BTC stack, fiat, assets, total wealth, and BTC ratio, a cleaner Accounts panel header with labeled/icon action bar and refined `AccountItemControl` cards, a balanced center toolbar (search input with search glyph, centered `DateCalendarSelector`, prominent `+ Add Transaction` CTA button) above a cleaner `DataGrid`, and cohesive right-column cards for Current Month header, Fixed Expenses panel, and Goals panel.
  5. **Reports Tab Data Presentation & Hierarchy**: The Reports tab (`ReportsView`, `DashboardDataUserControl`, `DashboardGridPanel`) presents financial data with stronger hierarchy and scannability: an integrated top toolbar/simulation bar combining the BTC price simulation strip and category filter configuration button, redesigned `DashboardDataUserControl` KPI cards (340px width, distinct header badge/icon, improved row padding, clear typographic contrast between left metric labels in `Geist` and right tabular values in `GeistMono`, subtle hover feedback for clickable/tooltip rows), polished chart containers and filter bars across Wealth Overview, Monthly Totals, Fixed vs Variable, BTC Metrics, Stack Velocity, Loans & Leverage, and By Categories sections, and a cleaner Monthly Totals `DataGrid` with right-aligned numeric columns and clear column header styling.

**Plans**: 4/4 plans executed
**Wave 1**
- [x] 57-01-PLAN.md — Foundation: Window borders, 34px CustomTitleBar chrome, global typography & control styles (`Border.card`, `Button.secondary`, DataGrid, inputs), bordered pill `DateCalendarSelector`, and `MainView` menu icons (D-01, D-02, D-03)

**Wave 2** *(blocked on Wave 1 completion)*
- [x] 57-02-PLAN.md — Transactions tab 3-column layout: Total Wealth card hierarchy, unified Accounts header bar, 2-row `AccountItemControl`, 56px center toolbar with `+ Add Transaction` icon button, 44px Month/Year right-column pill, and Fixed Expenses / Goals panels polish (D-02, D-03, D-04)
- [x] 57-03-PLAN.md — Reports tab data presentation & secondary tabs: integrated simulation & Category Filter toolbar, 340px `DashboardDataUserControl` KPI cards (`DashboardGridPanel` 340d/12d), elevated chart cards, `MonthlyTotalsGrid` `GeistMono` alignment, and `AvgPriceView` / `AssetsView` action button icons (D-02, D-03, D-05)

**Wave 3** *(blocked on Wave 2 completion)*
- [x] 57-04-PLAN.md — Modal windows border framing & dialog button icons across `ValtMessageBox` and all modals in `src/Valt.UI/Views/Main/Modals/` (D-01, D-02, D-03)

**UI hint**: yes

### Phase 58: New Database Onboarding Wizard

**Goal**: Improve onboarding for new users and users creating a new database by replacing the crowded single-screen Create New Database dialog with a clear, guided 3-step wizard (`Next → Next → Finish`) that explains each step in plain language: Step 1 (database file path and password), Step 2 (initial data language, preselected from current app language), and Step 3 (currency selector)
**Depends on**: Phase 57
**Requirements**: TBD
**Success Criteria** (what must be TRUE):

  1. The Create New Database modal presents a 3-step wizard with a clear step progress indicator and Back / Next / Finish / Cancel navigation.
  2. Step 1 guides the user through choosing the `.valt` database file path and setting/confirming the encryption password, with clear explanatory copy and step-level validation before advancing.
  3. Step 2 guides the user through choosing the initial data language (default categories/accounts), preselected based on the current application language, with clear explanation of what it affects.
  4. Step 3 guides the user through selecting their fiat currencies (explaining USD's mandatory role and how currencies are used), then completes database creation on Finish.
  5. All new wizard copy, labels, and validation messages are localized in English (`language.resx`), Portuguese (`language.pt-BR.resx`), and Spanish (`language.es.resx`), and `dotnet test` passes.

**Plans**: 2/2 plans executed

**Wave 1**
- [x] 58-01-PLAN.md — 3-step onboarding wizard (tri-locale resources + CreateDatabaseViewModel step state, Step 1 validation & app-language preselection + fixed 640x560 CreateDatabaseView.axaml + CreateDatabaseViewModelTests) (SC-1..SC-5 / D-01..D-05)

**Gap Closure** *(from 58-UAT.md)*
- [x] 58-02-PLAN.md — Restore native Valt GeistMono typography/modal font scale, increase fixed height to 640×640, reserve fixed Step 1 error slots (zero layout shift), and add ScrollViewer safety net

**UI hint**: yes

<details>
<summary>✅ v0.16 Smart Liquidity Pool Assets (Phase 59) — SHIPPED 2026-12-18</summary>

- [x] **Phase 59: Smart Liquidity Pool Assets (Uniswap V3 & V4)** — 5/5 plans, 7/7 UAT passed — shipped 2026-12-18

_Full phase details are archived in `.planning/milestones/v0.16-ROADMAP.md`._

</details>

<details>
<summary>✅ v0.17 Multi-DEX Liquidity Pool Support (Phases 60–61) — SHIPPED 2026-12-22</summary>

- [x] **Phase 60: Multi-DEX Liquidity Pool Support (PancakeSwap V3, SushiSwap V3, Aerodrome & Velodrome Slipstream)** — 3/3 plans — shipped 2026-12-22
- [x] **Phase 61: HyperSwap V3 on HyperEVM** — 2/2 plans — shipped 2026-12-22

_Full phase details are archived in `.planning/milestones/v0.17-ROADMAP.md`._

</details>

### 🚧 v0.18 Reports Live-Price & Data Freshness (Phases 62–63)

- [x] **Phase 62: Live-Price KPI Panels & Performance-Safe Refresh Strategy** — 4/4 plans — completed 2026-12-22
- [x] **Phase 63: Last-Closed-Day UI Disclaimers & Localization** — 2/2 plans — completed 2026-12-22

### Phase 62: Live-Price KPI Panels & Performance-Safe Refresh Strategy

**Goal**: Summary KPI panels in the Reports tab (All Time High, Statistics, Burn Rate) stay up-to-date with live BTC/fiat prices without causing UI lag or redundant historical recalculations on 30-second rate ticks.
**Depends on**: Nothing (first v0.18 phase)
**Requirements**: LIVE-01, LIVE-02, LIVE-03, PERF-01, PERF-02, PERF-03
**Success Criteria** (what must be TRUE):

  1. All Time High panel (`AllTimeHighReport`) reflects today's live wealth (`AccountsTotalState.CurrentWealth` / live `RatesState`) for ATH, days under water, and drawdown
  2. Statistics panel (`StatisticsReport`) reflects live BTC/fiat prices for today's / current-month metrics
  3. Burn Rate panel (`BurnRatePanelViewModel` / `GetBurnRateQuery`) reflects live BTC/fiat prices for today's spending and runway calculations
  4. `ReportsViewModel` gates live-price panel refreshes on Reports tab visibility (marking stale when inactive and refreshing immediately upon activation) and debounces `RatesState` property changes
  5. Live-price panel refreshes use lightweight today-only / cached-baseline calculations rather than rebuilding full `ReportDataProvider` history or redrawing all historical charts on every 30s tick
  6. Unit and integration tests cover live-price overrides and refresh gating/debouncing, and `dotnet test` passes

**Plans**: 4 plans
**Wave 1**
- [ ] 62-01-PLAN.md — AllTimeHigh O(1) live-wealth override (`ApplyLiveWealth`, `PostAthMinValue`, unit tests) (LIVE-01, PERF-03)
- [ ] 62-02-PLAN.md — Statistics O(1) live-wealth coverage (`WithCurrentWealth`, unit tests) (LIVE-02, PERF-03)
- [ ] 62-03-PLAN.md — BurnRate live-rate decorator (`LiveRateReportDataProvider`), `RunwayMonths`, and `System.Threading.Lock` baseline cache (LIVE-03, PERF-03)

**Wave 2** *(blocked on Wave 1 completion)*
- [ ] 62-04-PLAN.md — `BurnRatePanelViewModel` live-rate & runway UI + `ReportsViewModel` tab gating (PERF-01), 200ms debounce (PERF-02), O(1) live KPI updates, and full test suite (LIVE-01..03, PERF-01..03)

### Phase 63: Last-Closed-Day UI Disclaimers & Localization

**Goal**: Users can immediately tell which Reports tab panels, indicators, and charts use live prices vs. last-closed-day / cached daily prices.
**Depends on**: Phase 62
**Requirements**: DISC-01, DISC-02, DISC-03
**Success Criteria** (what must be TRUE):

  1. Every Reports panel, chart, and grid backed by last-closed-day or cached daily data (Market Indicators panel, Wealth Overview, Monthly Totals chart & grid, Expenses/Income by Category, Fixed vs Variable, BTC-Denominated Metrics, Stack Velocity, Loan Cost, Liquidation Distance) displays a clear `* based on prices from last day` note
  2. `DashboardDataUserControl` and chart/grid section headers or footers render the disclaimer cleanly without breaking existing card/grid alignment
  3. All disclaimer strings are localized in `language.resx`, `language.pt-BR.resx`, and `language.es.resx` with Designer parity, and `dotnet test` passes

**Plans**: 2 plans
**Wave 1**
- [ ] 63-01-PLAN.md — Tri-locale `Reports.Disclaimer.LastClosedDay` resources, `DashboardData.FooterNote` & `DashboardDataUserControl` footer, `IndicatorsPanelViewModel` wiring, and `ReportsView.axaml` disclaimers across all 9 chart/grid sections (DISC-01, DISC-02, DISC-03)

**Wave 2** *(blocked on Wave 1 completion)*
- [ ] 63-02-PLAN.md — `DashboardGridPanelTests` (`FooterNote`/`HasFooterNote`), `IndicatorsPanelViewModelTests` (wiring + tri-locale parity), and full `dotnet test Valt.sln --no-restore` verification (DISC-01, DISC-02, DISC-03)

---

### 📋 v0.19 Recurring Goals & Alerts Center (Phases 65–67)

- [x] **Phase 65: Recurring Goals (End-to-End)** — `Goal.IsRecurring` / `CloneForPeriod`, LiteDB persistence, startup/rollover materialization, UI badge & context menu, `GoalTools` MCP, tri-locale strings, and tests *(completed 2026-12-26)*
- [x] **Phase 66: Alerts Engine, Persistence & MCP** — Derived-state alerts evaluator for Loans, Leverage, LPs, Fixed Expenses & Goals, `AlertAcknowledgementEntity` snooze/dismiss with fingerprint resurfacing, `AlertSettings`, `AlertTools` MCP, and tests *(completed 2026-12-26)*
- [x] **Phase 67: Alerts Center UI, Deep-Linking & Settings** — `MainView` header bell & severity badge, `AlertsView` with Safe Mode & deep-linking, `SettingsView` toggles & thresholds, tri-locale strings, and UI/VM tests *(completed 2026-12-27)*

### Phase 65: Recurring Goals (End-to-End)

**Goal**: Monthly and yearly goals can auto-repeat into the next period without manual recreation, with full domain, persistence, UI, MCP, and localization support.
**Depends on**: Nothing (first v0.19 phase; Phase 64 directory already exists)
**Requirements**: RECG-01, RECG-02, RECG-03, RECG-04, RECG-05, RECG-06
**Success Criteria** (what must be TRUE):

  1. `Goal` supports `IsRecurring` and `RecurrenceSeriesId`, `CloneForPeriod(nextRefDate)` resets calculated fields via `IGoalType.ResetCalculated()` and shifts `Yearly` `StartDate` by 1 year (`Feb 29` → `Feb 28`), and `GoalEntity` persists/deserializes legacy documents null-safely.
  2. `MaterializeRecurringGoalsCommand` idempotently creates the next period's goal on DB open / app bootstrap and month/year rollover without duplicating `(RecurrenceSeriesId, Period, RefDate)`, marking `GoalProgressState` stale.
  3. `ManageGoalView` exposes an "Auto-repeat for next period" checkbox and `GoalsPanelView` shows a repeat badge and "Enable/Disable auto-repeat" context menu toggle.
  4. `GoalTools` MCP supports `isRecurring` in `CreateGoal`/`EditGoal` and returns `IsRecurring` in `GetGoals`/`GetGoal`; all new strings are localized in `en-US`, `pt-BR`, and `es`, and `dotnet test` passes.

**Plans**: 3/3 plans executed
**Wave 1**
- [x] 65-01-PLAN.md — Domain (`Goal.IsRecurring`, `RecurrenceSeriesId`, `SetRecurring`, `CloneForPeriod`, `Feb 29` → `Feb 28` clamping), LiteDB persistence (`recurring`/`recSeriesId`, indexes, null-safe legacy deserialization), and `GoalTests`/`GoalRepositoryTests` (RECG-01, RECG-04)

**Wave 2** *(blocked on Wave 1 completion)*
- [x] 65-02-PLAN.md — `GoalDTO`, `CreateGoal`/`EditGoal`, `SetGoalRecurrenceCommand`, `DeleteGoalHandler` predecessor-stop (D-02), `CopyGoalsFromLastMonth` exclusion (D-06), `MaterializeRecurringGoalsCommand` (D-01, D-03), and startup/rollover lifecycle wiring (RECG-02, RECG-03)

**Wave 3** *(blocked on Wave 2 completion)*
- [x] 65-03-PLAN.md — Tri-locale localization, `ManageGoalView` checkbox + height bump, `GoalsPanelView` repeat badge (D-04) & Safe-Mode context menu (D-05), `GoalTools` MCP parity, and full `dotnet test` verification (RECG-05, RECG-06)

**UI hint**: yes

### Phase 66: Alerts Engine, Persistence & MCP

**Goal**: Active portfolio risks, overdue/due-today fixed expenses, and decreasing-goal warnings are evaluated on demand from live domain state with fingerprint-aware snooze/dismiss persistence and MCP tool exposure.
**Depends on**: Phase 65
**Requirements**: ALRT-01, ALRT-02, ALRT-03, ALRT-04, ALRT-05
**Success Criteria** (what must be TRUE):

  1. `GetActiveAlertsQuery` evaluates all 5 alert categories (BTC-Backed Loans, Leveraged Positions, Liquidity Pools, Fixed Expenses, Decreasing Goals) from live domain state and returns `AlertDTO` items with `Severity`, `Fingerprint`, `SafeModeMessage`, and deep-link targets.
  2. `SnoozeAlertCommand`, `DismissAlertCommand`, and `ResetDismissedAlertsCommand` persist acknowledgements in LiteDB `alert_acknowledgements`, and an escalated state fingerprint (e.g., `Warning` → `Danger`) automatically resurfaces a previously dismissed alert.
  3. `AlertSettings` persists per-category enable/disable toggles and configurable thresholds (`LoanRepaymentLeadDays`, `DecreasingGoalWarningPercent`).
  4. `AlertTools` MCP exposes `GetAlerts`, `SnoozeAlert`, and `DismissAlert` with services forwarded in `McpServerService`, and unit/integration tests (`DatabaseTest` / `FakeClock`) pass.

**Plans**: 3/3 plans executed
**Wave 1**
- [x] 66-01-PLAN.md — Tracer: `Valt.App/Modules/Alerts` contracts, DTOs, `GetActiveAlertsQuery`/`Handler` (all 5 categories, `SafeModeMessage`, fingerprint resurfacing) & unit tests (`ALRT-01`, `ALRT-02`, `ALRT-04`)

**Wave 2** *(blocked on Wave 1 completion)*
- [x] 66-02-PLAN.md — `SnoozeAlert`/`DismissAlert`/`ResetDismissedAlerts` commands, LiteDB `AlertAcknowledgementEntity` (`alert_acknowledgements`), `AlertSettings`, DI wiring & `DatabaseTest` suites (`ALRT-03`, `ALRT-04`)

**Wave 3** *(blocked on Wave 2 completion)*
- [x] 66-03-PLAN.md — `AlertTools` MCP (`GetAlerts`, `SnoozeAlert`, `DismissAlert`), `McpServerService` DI forwarding, `AlertToolsTests` & full `dotnet test` gate (`ALRT-05`)

### Phase 67: Alerts Center UI, Deep-Linking & Settings

**Goal**: Users see active alerts at a glance from a severity-colored bell badge in the main header, can inspect/snooze/dismiss/deep-link to items in the Alerts Center, and can configure alert categories and thresholds in Settings.
**Depends on**: Phase 66
**Requirements**: ALUI-01, ALUI-02, ALUI-03, ALUI-04
**Success Criteria** (what must be TRUE):

  1. `MainView` header displays a Bell icon button with an active alert count badge colored by highest severity (`Critical` / `Warning` / `Info`), reactively refreshed (debounced) when transactions, goals, fixed expenses, assets, or `RatesState` change.
  2. `AlertsView` displays alerts sorted by severity descending then category, redacts monetary values when `SecureModeState` is enabled, supports **Go to item** tab/entity deep-linking, **Snooze (24h / 7d)**, **Dismiss**, empty state, and viewing/restoring snoozed/dismissed alerts.
  3. `SettingsView` includes an Alerts section with per-category toggles and threshold inputs (`LoanRepaymentLeadDays`, `DecreasingGoalWarningPercent`).
  4. All new UI strings are localized in `language.resx`, `language.pt-BR.resx`, and `language.es.resx` with Designer parity, and UI/ViewModel tests + `dotnet test` pass.

**Plans**: 4/4 plans executed (including 2 gap-closure plans)
**Wave 1**
- [x] 67-01-PLAN.md — Tracer: tri-locale strings, `AlertsView`/`AlertsViewModel`, `MainView` Bell button & severity badge, debounced refresh & `HasDatabaseOpen` lifecycle fix, and `AlertsViewModelTests` (`ALUI-01`, `ALUI-02`, `ALUI-04`)
- [x] 67-03-PLAN.md — Gap closure (G-67-7): `AlertKind` structured localization metadata on `AlertDTO` & `GetActiveAlertsHandler`, tri-locale alert content strings, and localized `AlertItemViewModel` (`ALUI-02`, `ALUI-04`)

**Wave 2** *(blocked on Wave 1 completion)*
- [x] 67-02-PLAN.md — `NavigateToAlertTargetMessage` deep-linking (`AssetsViewModel`, `FixedExpensesPanelViewModel`, `GoalsPanelViewModel`), `SettingsView` Alerts tab, `MainViewModelAlertsTests`/`AlertDeepLinkTests`/`SettingsViewModelAlertsTests`/`AlertsLocalizationTests`, and full `dotnet test` gate (`ALUI-01`..`ALUI-04`)
- [x] 67-04-PLAN.md — Gap closure (G-67-2): `AlertsView.axaml` layout polish (Material Design icon-driven buttons, card typography/color hierarchy, remove redundant footer Close button) & verification (`ALUI-02`)

**UI hint**: yes

---

### 📋 v0.20 Complete MCP Server Coverage (Phases 68–69)

- [x] **Phase 68: Budget MCP Parity** — Expose all unexposed Budget App commands/queries across `TransactionTools` (7), `FixedExpenseTools` (7), `AccountTools` (8), and `CategoryTools` (2), with `McpDataChangedNotification` and integration tests *(completed 2026-12-28)*
- [x] **Phase 69: Portfolio, Goals, AvgPrice, Alerts & Reports MCP Parity** — Expose all remaining unexposed App commands/queries across `AssetTools` (3), `GoalTools` (4), `AvgPriceTools` (2), `AlertTools` (1), and `ReportTools` (1), with integration tests and `.claude/docs/` updates *(completed 2026-12-28)*

### Phase 68: Budget MCP Parity

**Goal**: All unexposed Budget App-layer commands and queries (Transactions, Fixed Expenses, Accounts & Account Groups, Categories) are exposed via MCP tools with consistent DTOs, `McpDataChangedNotification` publishing, and integration tests.
**Depends on**: Nothing (first v0.20 phase)
**Requirements**: MCPB-01, MCPB-02, MCPB-03, MCPB-04, MCPB-05
**Success Criteria** (what must be TRUE):

  1. `TransactionTools` exposes `EditTransaction`, `GetTransactionById`, `DeleteTransactionGroup`, `BindTransactionToFixedExpense`, `UnbindTransactionFromFixedExpense`, `GetTransactionNames`, and `HasTransactionsForAccount`.
  2. `FixedExpenseTools` exposes `GetFixedExpensesOfMonth`, `GetFixedExpenseHistory`, `MarkFixedExpenseAsPaid`, `UnmarkFixedExpenseAsPaid`, `IgnoreFixedExpense`, `UndoIgnoreFixedExpense`, and `GetFixedExpenseNames`.
  3. `AccountTools` exposes `GetAccountSummaries`, `ChangeAccountVisibility`, `CreateAccountGroup`, `EditAccountGroup`, `DeleteAccountGroup`, `MoveAccountToGroup`, `MoveAccount`, and `MoveAccountGroup`; `CategoryTools` exposes `GetCategory` and `ChangeCategoryParent`.
  4. All new mutation tools publish `McpDataChangedNotification`, integration tests pass, and `dotnet test` is green.

**Plans**: 3/3 plans executed
**Wave 1**
- [x] 68-01-PLAN.md — Tracer: `CategoryTools` (2 tools) + `AccountTools` (8 tools) + `CategoryToolsTests` & `AccountToolsTests` (`MCPB-03`, `MCPB-04`, `MCPB-05`)

**Wave 2** *(blocked on Wave 1 completion)*
- [x] 68-02-PLAN.md — `FixedExpenseTools` (7 tools, existence pre-checks & date/ID guards) + `FixedExpenseToolsTests` (`MCPB-02`, `MCPB-05`)
- [x] 68-03-PLAN.md — `TransactionTools` (7 tools, polymorphic `EditTransaction` mapping) + `TransactionToolsTests` + full `Valt.Tests.Mcp` & `Valt.Tests.Architecture` verification (`MCPB-01`, `MCPB-05`)

### Phase 69: Portfolio, Goals, AvgPrice, Alerts & Reports MCP Parity

**Goal**: All remaining unexposed App-layer commands and queries across Assets, Goals, AvgPrice, Alerts, and Reports are exposed via MCP tools with `McpDataChangedNotification` publishing, integration tests, and `.claude/docs/` updates.
**Depends on**: Phase 68
**Requirements**: MCPP-01, MCPP-02, MCPP-03, MCPP-04, MCPP-05
**Success Criteria** (what must be TRUE):

  1. `AssetTools` exposes `EditAsset`, `GetBtcLoansDashboard`, and `PreviewLiquidityPool`.
  2. `GoalTools` exposes `RecalculateGoal`, `GetStaleGoals`, `CopyGoalsFromLastMonth`, and `MaterializeRecurringGoals`.
  3. `AvgPriceTools` exposes `GetAvgPriceTotals` and `MoveLine`; `AlertTools` exposes `ResetDismissedAlerts`; `ReportTools` exposes `GetSpendingEvolution`.
  4. All new mutation tools publish `McpDataChangedNotification`, integration tests pass, `.claude/docs/` is updated, and `dotnet test` is green.

**Plans**: 4/4 plans executed
**Wave 1**
- [x] 69-01-PLAN.md — Tracer: `AlertTools.ResetDismissedAlerts` + `ReportTools.GetSpendingEvolution` + `AlertToolsTests` & `ReportToolsTests` (`MCPP-04`, `MCPP-05`)

**Wave 2** *(blocked on Wave 1 completion)*
- [x] 69-02-PLAN.md — `AssetTools` (`EditAsset`, `GetBtcLoansDashboard`, `PreviewLiquidityPool`) + `AssetToolsTests` (`MCPP-01`, `MCPP-05`)
- [x] 69-03-PLAN.md — `GoalTools` (`RecalculateGoal`, `GetStaleGoals`, `CopyGoalsFromLastMonth`, `MaterializeRecurringGoals`) & `AvgPriceTools` (`GetAvgPriceTotals`, `MoveLine`) + `GoalToolsTests` & `AvgPriceToolsTests` (`MCPP-02`, `MCPP-03`, `MCPP-05`)

**Wave 3** *(blocked on Wave 2 completion)*
- [x] 69-04-PLAN.md — `McpServiceForwardingTests`, `.claude/docs/{assets,goals,avgprice,reports}.md` updates, and full `Valt.Tests.Mcp` & `Valt.Tests.Architecture` verification (`MCPP-05`)

---
*Last updated: 2026-12-28 — Milestone v0.20 initialized (Phases 68–69)*
