# Plan 59-03 Summary: CQRS Commands/Queries, AssetDTO/AssetQueries Mapping & Background Refresh Job

**Status:** Complete
**Tests:** 5/5 passed (`LiquidityPoolHandlerTests`)

## Delivered
- Extended `AssetDTO` and `AssetDetailsInputDTO` (`LiquidityPoolDetailsInputDTO`).
- Implemented `CreateLiquidityPoolCommand/Validator/Handler`, `RefreshLiquidityPoolCommand/Handler`, `PreviewLiquidityPoolQuery/Handler`, and `EditAssetHandler`/`EditAssetValidator` LP support (preserving cached on-chain state when identity is unchanged and re-fetching when Protocol/Network/TokenId changes).
- Updated `AssetQueries` (`MapLiquidityPool` + `GetSummaryAsync` Net Worth aggregation honoring `IncludeUncollectedFeesInValue`) and `AssetPriceUpdaterJob` (auto-refreshing non-sold `LiquidityPoolDetails` assets).
