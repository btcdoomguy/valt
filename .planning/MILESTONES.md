# Milestones

## v0.17 Multi-DEX Liquidity Pool Support (Shipped: 2026-12-22)

**Phases completed:** 2 phases (Phases 60–61), 5 plans, 7 tasks

**Key accomplishments:**

- Extended `LiquidityPoolProtocol` with `PancakeSwapV3`, `SushiSwapV3`, `AerodromeSlipstream`, `VelodromeSlipstream`, and `HyperSwapV3`, and added `LiquidityPoolNetwork.HyperEvm` (Chain ID `999`).
- Extracted `V3StylePoolProviderBase` (reused across Uniswap V3, PancakeSwap V3, SushiSwap V3, and HyperSwap V3) and implemented `SlipstreamPoolProvider` (`int24 tickSpacing` + `ICLPool.fee()`) for Aerodrome (Base) and Velodrome (Optimism).
- Configured verified NFPM & Factory/CLFactory contracts and public RPC failover in `ChainRegistry`, and added HyperEVM stablecoin/BTC recognition (`USD₮0`, `USDT0`, `feUSD`, `USDH`, `UBTC`) to `TokenUsdPriceResolver`.
- Updated `CreateLiquidityPoolValidator`, `ManageAssetViewModel`, `AssetViewModel`, MCP `AssetTools`, `.claude/docs/assets.md`, and unit/MCP tests (125/125 LiquidityPool tests passing).

---

## v0.16 Smart Liquidity Pool Assets (Shipped: 2026-12-18)

**Phases completed:** 1 phase (Phase 59), 5 plans, 11 tasks

**Key accomplishments:**

- Added `AssetTypes.LiquidityPool = 9` and `LiquidityPoolDetails` with live position valuation, uncollected fees, toggleable `IncludeUncollectedFeesInValue` for Net Worth, range status (`InRange`/`BelowRange`/`AboveRange`/`Closed`) & position %, and optional analytics (Total PnL with `RealizedFeesValue`, HODL Value, Impermanent Loss, Estimated Fee APR).
- Built a zero-external-Web3-dependency on-chain RPC layer (`Keccak256`, `AbiEncoder`/`AbiDecoder`, `EvmJsonRpcClient` with public RPC failover & custom RPC override, `ChainRegistry`, `ConcentratedLiquidityMath`) plus extensible `UniswapV3PoolProvider` (Base/Ethereum/Arbitrum/Polygon/Optimism) and `UniswapV4PoolProvider` (Base/Ethereum/Arbitrum, native ETH support), `Erc20MetadataCache` (`System.Threading.Lock`), and 3-tier `TokenUsdPriceResolver` (zero extra HTTP calls for `cbBTC/USDC`).
- Wired CQRS commands/queries (`CreateLiquidityPool`, `RefreshLiquidityPool`, `PreviewLiquidityPool`, `EditAsset`), `AssetDTO`/`AssetQueries` Net Worth aggregation, and automatic background refresh in `AssetPriceUpdaterJob`.
- Built tri-locale UI (`en-US`/`pt-BR`/`es`, 27 keys): `ManageAssetView` Protocol→Network dynamic filtering + **Fetch Position** live preview + collapsible Optional Analytics, Teal `AssetsView` card with status pill/range bar/balances/fees, full details panel, `Refresh Pool Data` context action, and `SoldAssetDetailsCard` support.
- Exposed `CreateLiquidityPool` and `RefreshLiquidityPool` MCP tools in `AssetTools` with `ILiquidityPoolStateFetcher` forwarded in `McpServerService`, updated `.claude/docs/assets.md`, verified 484/484 Asset & Liquidity Pool tests passing, and completed 7/7 desktop UAT with 0 issues.

---

## v0.9 Goal Transparency — Transaction Breakdown (Shipped: 2026-10-07)

**Phases completed:** 3 phases, 11 plans, 25 tasks

**Known verification overrides:** 9 deferred items acknowledged at close (see STATE.md Deferred Items — all predate v0.9).

**Key accomplishments:**

- CQRS query exposing contributing transactions for all 9 transaction-based goal strategies with running totals that reconcile exactly with `CalculateProgressAsync` — via a calculator-level row-exposure mechanism with aggregates re-derived as row sums (selection logic cannot drift from progress math); NetWorthBtc is the sole typed NotSupported type.
- `GetIncomeRows` as the single fiat-income selection path plus 8 calculator overrides covering mixed-sign merges, category filtering, incremental percentage running totals, signed sats buckets, purchase counts, and sold-sats — the BitcoinHodl strategy was code-verified as transaction-based and included per user decision.
- Goal Summary modal UI: "View summary" context-menu item (allow-list gating, secure-mode disable), chromeless resizable modal with 7-column read-only DataGrid, per-strategy-unit running-total formatting with RunningTotal-delta semantic colors, empty counterpart cells (no fabricated zeros), focal reconciled-total header strip, and localized empty state.
- `GetGoalContributingTransactions` MCP tool on `GoalTools` with typed `Supported`/`Error` contract; integration tests prove MCP DTO byte-parity with the App query through real DI (NetWorthBtc `Supported=false`, unknown-id null, query-failure typed error).
- Full localization of the feature in en/pt-BR/es (1048-key tri-locale parity) and `.claude/docs/goals.md` documentation of the View Summary flow, query contract, and MCP tool.
- Quality gates: 3 phase verifications passed (20/20, 27/27, 14/14 must-haves), milestone integration check passed (all 8 requirements wired end-to-end), two human sign-offs (visual + end-to-end MCP parity), code review found 1 critical + 8 warnings — all fixed; final suite 1822/1822 green.

**Known deferred items at close:** 10 (see STATE.md Deferred Items — 9 pre-existing debug/quick-task items plus pending v0.8 phases 46–48)

---

## v0.6 Documentation Site Refresh (Shipped: 2026-07-17)

**Phases completed:** 7 phases, 17 plans, 42 tasks

**Key accomplishments:**

- Corrected factual errors in Valt public documentation (LiteDB database, CSV import/export, four main tabs, nine asset types, and Reports export behavior) across Portuguese and English pages, with the sibling `valt-docs` site building cleanly.
- Aligned ROADMAP.md and .claude/docs/assets.md with the code-corrected four main tabs and nine asset types, then verified the sibling `valt-docs` site builds cleanly with `mkdocs build --strict`.
- Rewrote the bilingual public Assets page to replace the outdated sale-transaction section with the actual Mark as Sold semantics, Asset Sold History, BTC-backed Loans, and Asset Groups sections.
- Verified the English Assets page already mirrors the Portuguese rewrite with Mark as Sold, Sold Asset History, BTC-Backed Loans, and Asset Groups sections, using terminology from language.resx.
- Ran the final docs quality gate for the Assets page rewrite: strict MkDocs build is green, bilingual heading parity is verified, and the content review checklist confirms the Portuguese and English pages are accurate, complete, and consistent with the Valt app language files.
- Rewrote the Portuguese Reports page to accurately document the custom BTC price simulation, current summary dashboards, wealth overview line chart, monthly totals line chart + data grid, categories horizontal bar charts, and the correct export behavior.
- Rewrote the English Reports page to mirror the Portuguese rewrite, using exact English UI labels from `language.resx`, and verified bilingual parity and MkDocs strict build.
- Updated Portuguese Goals page with all 10 current goal types, a dedicated price-data section, staleness/recalculation semantics, and three worked examples, verified by `mkdocs build --strict`.
- Mirrored the updated Portuguese Goals page into English with exact app terminology and verified bilingual heading parity and MkDocs strict build.
- Marked GOAL-01, GOAL-02, and GOAL-03 as Complete in REQUIREMENTS.md after verifying both Goals pages satisfy the requirements and the documentation site builds cleanly.
- Portuguese Fixed Expenses docs now cover the four record states with exact app labels, the yearly overview modal with conceptual out-of-range detection, and the account-vs-currency binding exclusivity — all sourced from app code and language files.
- English Fixed Expenses docs now mirror the Portuguese page exactly — four record states with exact app labels, yearly overview with conceptual out-of-range detection, and account-vs-currency exclusivity note — with the strict MkDocs build passing clean.
- Portuguese MCP Server page now documents the complete current toolset: AssetTools (28 tools, 5 grouped subsections, parameter tables for the 7 loan-state/sold-asset tools) plus IndicatorTools, with the stale 45-tool claim corrected to 80+ and an Ativos cross-link added.
- English MCP Server page now mirrors the complete Portuguese toolset documentation: AssetTools (28 tools, 5 grouped subsections, parameter tables for the 7 loan-state/sold-asset tools) plus IndicatorTools, with the stale 45-tool claim corrected to 80+ and an Assets cross-link — verified by bilingual parity greps and a green `mkdocs build --strict` gate.
- Created the bilingual Settings & Configuration page, wired it into the MkDocs navigation with dual translations, and converted three existing bare settings references into cross-links — strict build now translates 19 navigation elements.
- Replaced 7 drifted MCP tool category tables in both pt-BR and en-US docs with 61 code-verified tool names, eliminating 28 phantom names and restoring the documented count to 90 tools.
- Closed QA-03 by applying the 12-check content review matrix to all 18 v0.6 documentation files, produced the required 38-QA-CHECKLIST.md artifact, and marked Phase 38 / v0.6 milestone complete.

**Known deferred items at close:** 7 (see STATE.md Deferred Items)

**Known gaps/issues:**

- 38-VERIFICATION.md shows `gaps_found` because it was generated before the 38-03 QA sweep plan was executed; the QA-03 gap is closed by the committed 38-QA-CHECKLIST.md.

---

## v0.5 Asset Sold History (Shipped: 2026-07-14)

**Phases completed:** 3 phases, 12 plans, 27 tasks

**Key accomplishments:**

- Asset aggregate gains first-class IsSold, DateSold, and PreviousVisibility properties with MarkAsSold/UndoSale methods, LiteDB persistence mapping, and builder/test support.
- CQRS command/validator/handler pipelines for marking assets as sold and undoing sales, backed by domain and handler unit tests with IClock-driven date validation.
- Active/sold read-model split with AssetDTO sold-state fields, a new GetSoldAssets query, and query tests proving sold assets are excluded from active views and totals.
- AssetPriceUpdaterJob now returns false early in `ShouldUpdatePrice` when `asset.IsSold` is true, and unit tests prove the price provider is never invoked for sold assets.
- Built a chromeless 850x650 Asset Sold History modal with a DataGrid list, per-type details card, and Restore Asset undo action, integrated into the Assets tab toolbar.
- Wired the active Assets view to the MarkAssetAsSold command via a DateSoldPrompt modal, replacing the old "Sell" action with confirmation, date selection, optional proceeds transaction, and view refresh.
- Structured dialog result and caller-side refresh so a restored asset reappears in the main Assets tab immediately after undoing a sale from History.
- Exposed mark-sold, undo-sale, and list-sold-asset operations through the embedded MCP server via three new `AssetTools` methods that dispatch existing App-layer commands and queries.
- Asset module documentation now covers the sold-state domain behavior, the Sold Asset History UI flow, and the three new MCP tools (`MarkAssetAsSold`, `UndoAssetSale`, `ListSoldAssets`).
- NUnit integration tests prove the AssetTools mark/undo/list cycle and notification behavior end-to-end, with a restored GetLatestLoanState tool that unblocked the test project.

**Known deferred items at close:** 6 (see STATE.md Deferred Items)

**Known gaps/issues:**

- Two live-API integration tests (`CoinGeckoProviderTests`, `BitcoinDominanceProviderTests`) fail with `403 Forbidden` in the current environment; unrelated to v0.5 and deferred as out-of-scope.

---
