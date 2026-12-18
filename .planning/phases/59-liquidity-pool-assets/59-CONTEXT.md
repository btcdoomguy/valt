# Phase 59: Smart Liquidity Pool Assets (Uniswap V3 & V4) - Context

**Gathered:** 2026-12-18
**Status:** Ready for planning
**Source Design:** `/home/vmabellini/.gemini/antigravity-cli/brain/b9695153-e1bd-4127-97c7-199e7078a865/implementation_plan.md`

<domain>
## Phase Boundary

Add a first-class **Liquidity Pool (`AssetTypes.LiquidityPool = 9`)** asset type to Valt's Assets module — modeled after `LeveragedPosition` — that automatically fetches live on-chain concentrated liquidity position state for **Uniswap V3** and **Uniswap V4** via direct public JSON-RPC (`eth_call`), primarily targeting pairs like `cbBTC/USDC` on Base while supporting any ERC-20 or native-ETH pair across supported networks.

</domain>

<decisions>
## Implementation Decisions

### Protocols & Networks
- **D-01 (Initial Protocols):** Support **Uniswap V3** (Base, Ethereum, Arbitrum, Polygon, Optimism) and **Uniswap V4** (Base, Ethereum, Arbitrum) via an extensible `ILiquidityPoolProvider` strategy interface so future protocols (e.g., Aerodrome Slipstream, PancakeSwap V3) can be added cleanly.
- **D-02 (Zero External Web3 NuGet Dependencies):** Implement a lightweight, self-contained EVM JSON-RPC (`eth_call`) + static ABI encoder/decoder + Ethereum Keccak-256 (padding `0x01`) + `ConcentratedLiquidityMath` layer in `Valt.Infra/Modules/Assets/LiquidityPools/` over `HttpClient` and `System.Numerics.BigInteger` — do NOT add `Nethereum.Web3`.
- **D-03 (Public RPCs + Custom Override):** Ship prioritized default public RPC endpoints per chain in `ChainRegistry` with automatic failover on timeout/rate-limit, plus an optional per-position `CustomRpcUrl` override.

### Official Contract Addresses
- **Uniswap V3:**
  - Base: `NFPM = 0x03a520b32C04BF3bEEf7BEb72E919cf822Ed34f1`, `Factory = 0x33128a8fC17869897dcE68Ed026d694621f6FDfD`
  - Ethereum / Arbitrum / Polygon / Optimism: `NFPM = 0xC36442b4a4522E871399CD717aBDD847Ab11FE88`, `Factory = 0x1F98431c8aD98523631AE4a59f267346ea31F984`
- **Uniswap V4:**
  - Base: `PositionManager = 0x7c5f5a4bbd8fd63184577525326123b519429bdc`, `StateView = 0xa3c0c9b65bad0b08107aa264b0f3db444b867a71`
  - Ethereum: `PositionManager = 0xbd216513d74c8cf14cf4747e6aaa6420ff64ee9e`, `StateView = 0x7ffe42c4a5deea5b0fec41c94c136cf115597227`
  - Arbitrum: `PositionManager = 0xd88f38f930b7952f2db2432cb002e7abbf3dd869`, `StateView = 0x76fd297e2d437cd7f76d50f01afe6160f86e9990`

### Value, Fees & Net Worth
- **D-04 (Net Worth Value):** Live Position Value + Uncollected Fees, controlled by `IncludeUncollectedFeesInValue` (default `true`). When `true`, `CalculateCurrentValue` returns `PositionValue + UncollectedFeesValue`; when `false`, `PositionValue` only (uncollected fees still shown on card/details).
- **D-05 (Uncollected Fees Calculation):** Compute exact uncollected fees via on-chain `feeGrowthInside` math (`uint256` modular subtraction) rather than `collect.staticCall` so it works reliably without requiring `ownerOf` impersonation.
- **D-06 (Realized/Claimed Fees):** Include an optional editable `RealizedFeesValue` (default `0`) so cumulative PnL and Fee APR remain accurate after harvesting fees on-chain.

### Analytics & Pricing
- **D-07 (Optional Initial Deposit Analytics):** Support optional `InitialDepositValue`, `InitialToken0Amount`, `InitialToken1Amount`, and `OpenedDate` to compute Total PnL (`PositionValue + UncollectedFeesValue + RealizedFeesValue - InitialDepositValue`), Impermanent Loss vs. HODL (`PositionValue - HodlValue`), and Estimated Fee APR.
- **D-08 (Token USD Pricing):**
  1. Known USD stablecoins (`USDC`, `USDT`, `DAI`, `USDbC`, `USDe`, etc.) = `$1.00`, deriving the paired token's USD price directly from pool `sqrtPriceX96` (zero extra HTTP calls for `cbBTC/USDC`).
  2. BTC-pegged tokens (`cbBTC`, `WBTC`, `tBTC`) fall back to Valt's live BTC price when neither token is a stablecoin.
  3. Arbitrary non-stable/non-BTC tokens fall back to DefiLlama's free keyless endpoint (`https://coins.llama.fi/prices/current/{chain}:{address}`).
  4. Native ETH in Uniswap V4 (`currency0 == 0x0000...0000`) resolves as `ETH` with `18` decimals.
- **D-09 (Human-Friendly Price Display):** Auto-set `InvertPriceDisplay = true` when Token0 is a USD stablecoin so range displays as `$68,000 – $92,000` (USD per BTC) instead of inverted decimals.

### UI, Background Updates & MCP
- **D-10 (ManageAsset Modal UX):** Add `Liquidity Pool` to `ManageAssetView` with Protocol dropdown (dynamically filtering supported Networks), Network dropdown, Position NFT ID input + **Fetch Position** button (`PreviewLiquidityPoolQuery`) that auto-suggests asset name (e.g., `cbBTC/USDC 0.05% (Base)`) and previews live pair, range, balances, and uncollected fees before saving.
- **D-11 (Assets Tab & History):** Card shows pair/fee tier, In-Range/Below/Above/Closed badge, range position bar, Token0/Token1 split, Uncollected Fees, and total value (with optional PnL %). Details panel shows full breakdown (token USD values, per-token fees, range bounds, current price, PnL, IL vs. HODL, Fee APR, last updated). Context menu adds `Refresh Pool Data` (`RefreshLiquidityPoolCommand`). `SoldAssetDetailsCard` supports Liquidity Pool display.
- **D-12 (Background Refresh):** Extend `AssetPriceUpdaterJob` to refresh active (non-sold) `LiquidityPoolDetails` assets via `ILiquidityPoolStateFetcher`.
- **D-13 (MCP & Localization):** Expose `CreateLiquidityPool`, `RefreshLiquidityPool`, and LP fields in `GetAssets`/`GetAsset` in `AssetTools.cs`; forward `ILiquidityPoolStateFetcher` in `McpServerService.ForwardServicesFromMainApp()`; add tri-locale strings (`language.resx`, `language.pt-BR.resx`, `language.es.resx`); use `System.Threading.Lock` for thread-safe caches (like `Erc20MetadataCache`).

### Claude's Discretion
- Exact wave breakdown and plan file granularity (tracer-first vertical slice vs. clean multi-wave decomposition).
- Exact UI styling details (colors, spacing, control hierarchy) consistent with Phase 57's look & feel (`Geist`/`GeistMono`, Material Design icons, card dimensions `230×364`).
- Exact test fixture values and builder helpers in `Valt.Tests`.

</decisions>

<canonical_refs>
## Canonical References

- `.claude/docs/assets.md` — Assets module architecture, CQRS, serialization, UI, and MCP patterns
- `src/Valt.Core/Modules/Assets/Asset.cs` & `Details/LeveragedPositionDetails.cs` — Aggregate root and reference complex asset details
- `src/Valt.Infra/Modules/Assets/AssetDetailsSerializer.cs`, `Queries/AssetQueries.cs`, `Services/AssetPriceUpdaterJob.cs` — Persistence, query mapping, and background updater
- `src/Valt.Infra/Mcp/Tools/AssetTools.cs` & `Server/McpServerService.cs` — MCP tool definitions and DI forwarding
- `src/Valt.UI/Views/Main/Tabs/Assets/AssetsView.axaml`, `Models/AssetViewModel.cs`, `Views/Main/Modals/ManageAsset/ManageAssetView.axaml`, `ManageAssetViewModel.cs`, `Services/AssetFormBuilder.cs`, `Views/Main/Modals/SoldAssetHistory/SoldAssetDetailsCard.axaml` — UI touchpoints
- `/home/vmabellini/.gemini/antigravity-cli/brain/b9695153-e1bd-4127-97c7-199e7078a865/implementation_plan.md` — Full approved technical design

</canonical_refs>

<deferred>
## Deferred Ideas

- Aerodrome Slipstream (Base) including staked Gauge AERO rewards
- PancakeSwap V3 / Solana CLMM (Raydium / Orca / Meteora)
- Manual / offline Liquidity Pool mode (range + amounts without RPC)
- Historical fee-claim / rebalance snapshot timeline (similar to BTC Loans)
- Global RPC endpoint configuration in SettingsView

</deferred>
