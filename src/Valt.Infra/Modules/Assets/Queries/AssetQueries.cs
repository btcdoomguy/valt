using Valt.App.Modules.Assets.Contracts;
using Valt.App.Modules.Assets.DTOs;
using Valt.Core.Common;
using Valt.Core.Modules.Assets;
using Valt.Core.Modules.Assets.Details;
using Valt.Infra.DataAccess;

namespace Valt.Infra.Modules.Assets.Queries;

internal sealed class AssetQueries : IAssetQueries
{
    private readonly ILocalDatabase _localDatabase;

    public AssetQueries(ILocalDatabase localDatabase)
    {
        _localDatabase = localDatabase;
    }

    public Task<IReadOnlyList<AssetDTO>> GetAllAsync()
    {
        var entities = _localDatabase.GetAssets()
            .Find(x => !x.IsSold)
            .OrderByDescending(x => x.Visible)
            .ThenBy(x => x.DisplayOrder)
            .ThenBy(x => x.Name)
            .ToList();

        var dtos = entities.Select(MapToDto).ToList();
        return Task.FromResult<IReadOnlyList<AssetDTO>>(dtos);
    }

    public Task<IReadOnlyList<AssetDTO>> GetSoldAsync()
    {
        var entities = _localDatabase.GetAssets()
            .Find(x => x.IsSold)
            .OrderByDescending(x => x.DateSold)
            .ThenBy(x => x.Name)
            .ToList();

        var dtos = entities.Select(MapToDto).ToList();
        return Task.FromResult<IReadOnlyList<AssetDTO>>(dtos);
    }

    public Task<IReadOnlyList<AssetDTO>> GetVisibleAsync()
    {
        var entities = _localDatabase.GetAssets()
            .Find(x => x.Visible && !x.IsSold)
            .OrderBy(x => x.DisplayOrder)
            .ThenBy(x => x.Name)
            .ToList();

        var dtos = entities.Select(MapToDto).ToList();
        return Task.FromResult<IReadOnlyList<AssetDTO>>(dtos);
    }

    public Task<IReadOnlyList<AssetDTO>> GetByTypeAsync(AssetTypes assetType)
    {
        var typeId = (int)assetType;
        var entities = _localDatabase.GetAssets()
            .Find(x => !x.IsSold && x.AssetTypeId == typeId)
            .OrderByDescending(x => x.Visible)
            .ThenBy(x => x.DisplayOrder)
            .ThenBy(x => x.Name)
            .ToList();

        return Task.FromResult<IReadOnlyList<AssetDTO>>(entities.Select(MapToDto).ToList());
    }

    public Task<IReadOnlyList<AssetDTO>> GetNetWorthActiveAsync()
    {
        var entities = _localDatabase.GetAssets()
            .Find(x => !x.IsSold && x.IncludeInNetWorth)
            .OrderByDescending(x => x.Visible)
            .ThenBy(x => x.DisplayOrder)
            .ThenBy(x => x.Name)
            .ToList();

        return Task.FromResult<IReadOnlyList<AssetDTO>>(entities.Select(MapToDto).ToList());
    }

    public Task<AssetDTO?> GetByIdAsync(string id)
    {
        var entity = _localDatabase.GetAssets().FindById(new LiteDB.ObjectId(id));
        return Task.FromResult(entity is null ? null : MapToDto(entity));
    }

    public Task<AssetSummaryDTO> GetSummaryAsync(string mainCurrencyCode, decimal? btcPriceUsd = null, IReadOnlyDictionary<string, decimal>? fiatRates = null, decimal? customBtcPriceUsd = null)
    {
        var entities = _localDatabase.GetAssets().Find(x => !x.IsSold).ToList();

        var includedAssets = entities
            .Where(x => x.IncludeInNetWorth)
            .Select(e => e.AsDomainObject())
            .ToList();

        var valuesByCurrency = includedAssets
            .GroupBy(a => a.GetCurrencyCode())
            .Select(g => new AssetValueByCurrencyDTO
            {
                CurrencyCode = g.Key,
                TotalValue = g.Sum(a => GetValueForSummary(a, fiatRates, customBtcPriceUsd)),
                AssetCount = g.Count()
            })
            .ToList<AssetValueByCurrencyDTO>();

        var (totalValueInMainCurrency, totalAssetsValueInMainCurrency, totalLiabilitiesInMainCurrency, liabilitiesCount, totalValueInSats, cryptoValueInSats) =
            CalculateSummaryTotals(includedAssets, mainCurrencyCode, fiatRates, customBtcPriceUsd ?? btcPriceUsd, customBtcPriceUsd);

        var summary = new AssetSummaryDTO
        {
            TotalAssets = entities.Count,
            VisibleAssets = entities.Count(x => x.Visible),
            AssetsIncludedInNetWorth = includedAssets.Count,
            ValuesByCurrency = valuesByCurrency,
            TotalAssetsValueInMainCurrency = Math.Round(totalAssetsValueInMainCurrency, 2),
            TotalLiabilitiesInMainCurrency = Math.Round(totalLiabilitiesInMainCurrency, 2),
            LiabilitiesCount = liabilitiesCount,
            TotalValueInMainCurrency = Math.Round(totalValueInMainCurrency, 2),
            TotalValueInSats = totalValueInSats,
            CryptoValueInSats = cryptoValueInSats
        };

        return Task.FromResult(summary);
    }

    private static (decimal TotalValue, decimal TotalAssetsValue, decimal TotalLiabilitiesValue, int LiabilitiesCount, long TotalSats, long CryptoSats)
        CalculateSummaryTotals(IReadOnlyList<Asset> includedAssets, string mainCurrencyCode, IReadOnlyDictionary<string, decimal>? fiatRates, decimal? effectiveBtcPriceUsd, decimal? customBtcPriceUsd = null)
    {
        var totalValueInMainCurrency = 0m;
        var totalAssetsValueInMainCurrency = 0m;
        var totalLiabilitiesInMainCurrency = 0m;
        var liabilitiesCount = 0;
        long totalValueInSats = 0;
        long cryptoValueInSats = 0;

        if (!effectiveBtcPriceUsd.HasValue || fiatRates is null)
            return (totalValueInMainCurrency, totalAssetsValueInMainCurrency, totalLiabilitiesInMainCurrency, liabilitiesCount, totalValueInSats, cryptoValueInSats);

        foreach (var asset in includedAssets)
        {
            var value = GetValueForSummary(asset, fiatRates, customBtcPriceUsd);
            var currency = asset.GetCurrencyCode();
            var isLiability = asset.Details is BtcLoanDetails;

            var valueInUsd = ConvertToUsd(value, currency, fiatRates);
            var valueInMainCurrency = ConvertToMainCurrency(value, valueInUsd, currency, mainCurrencyCode, fiatRates);

            totalValueInMainCurrency += valueInMainCurrency;

            if (isLiability)
            {
                var debtValue = ((BtcLoanDetails)asset.Details).CalculateTotalDebt();
                var debtInUsd = ConvertToUsd(debtValue, currency, fiatRates);
                var debtInMainCurrency = ConvertToMainCurrency(debtValue, debtInUsd, currency, mainCurrencyCode, fiatRates);
                totalLiabilitiesInMainCurrency += debtInMainCurrency;
                liabilitiesCount++;
            }
            else
            {
                totalAssetsValueInMainCurrency += valueInMainCurrency;
            }

            if (effectiveBtcPriceUsd.Value > 0)
            {
                var btcAmount = valueInUsd / effectiveBtcPriceUsd.Value;
                var assetSats = (long)(btcAmount * 100_000_000);
                totalValueInSats += assetSats;

                if (asset.Details.AssetType == AssetTypes.Crypto)
                    cryptoValueInSats += assetSats;
            }
        }

        return (totalValueInMainCurrency, totalAssetsValueInMainCurrency, totalLiabilitiesInMainCurrency, liabilitiesCount, totalValueInSats, cryptoValueInSats);
    }

    private static decimal ConvertToUsd(decimal value, string currency, IReadOnlyDictionary<string, decimal> fiatRates)
    {
        if (currency == FiatCurrency.Usd.Code)
            return value;

        return fiatRates.TryGetValue(currency, out var rate) && rate > 0
            ? value / rate
            : 0m;
    }

    private static decimal ConvertToMainCurrency(decimal valueInOriginalCurrency, decimal valueInUsd, string originalCurrency, string mainCurrencyCode, IReadOnlyDictionary<string, decimal> fiatRates)
    {
        if (originalCurrency == mainCurrencyCode)
            return valueInOriginalCurrency;

        if (fiatRates.TryGetValue(mainCurrencyCode, out var mainRate))
            return valueInUsd * mainRate;

        return 0m;
    }

    /// <summary>
    /// Gets the value to use for portfolio summary calculations.
    /// For leveraged positions, returns only the P&amp;L (not the full position value).
    /// For LONG BTC-collateral leveraged positions, returns only the P&amp;L so the BTC
    /// collateral is not counted twice (it is already tracked as BTC holdings).
    /// For SHORT BTC-collateral leveraged positions, returns the full position value.
    /// For BTC loans, returns -TotalDebt (pure liability, collateral tracked separately).
    /// For BTC lending, returns amount lent + earned interest.
    /// For other assets, returns the current value.
    /// </summary>
    private static decimal GetValueForSummary(
        Asset asset,
        IReadOnlyDictionary<string, decimal>? fiatRates,
        decimal? customBtcPriceUsd)
    {
        return asset.Details switch
        {
            LeveragedPositionDetails leveraged => GetLeveragedValueForSummary(leveraged, fiatRates, customBtcPriceUsd),
            BtcLoanDetails btcLoan => btcLoan.CalculateCurrentValue(btcLoan.CurrentBtcPriceInLoanCurrency),
            BtcLendingDetails btcLending => btcLending.CalculateCurrentValue(0),
            _ => asset.GetCurrentValue()
        };
    }

    private static decimal GetLeveragedValueForSummary(
        LeveragedPositionDetails leveraged,
        IReadOnlyDictionary<string, decimal>? fiatRates,
        decimal? customBtcPriceUsd)
    {
        var effectivePrice = GetEffectiveLeveragedPrice(leveraged, fiatRates, customBtcPriceUsd);

        return leveraged.CollateralAssetType == LeveragedPositionCollateralAssetType.Btc
            ? leveraged.IsLong
                ? leveraged.CalculatePnL(effectivePrice)
                : leveraged.CalculateCurrentValue(effectivePrice)
            : leveraged.CalculatePnL(effectivePrice);
    }

    private static decimal GetEffectiveLeveragedPrice(
        LeveragedPositionDetails leveraged,
        IReadOnlyDictionary<string, decimal>? fiatRates,
        decimal? customBtcPriceUsd)
    {
        if (!customBtcPriceUsd.HasValue || fiatRates is null || !IsBtcLeveragedPosition(leveraged))
            return leveraged.CurrentPrice;

        if (leveraged.CurrencyCode == FiatCurrency.Usd.Code)
            return customBtcPriceUsd.Value;

        return fiatRates.TryGetValue(leveraged.CurrencyCode, out var rate) && rate > 0
            ? customBtcPriceUsd.Value * rate
            : leveraged.CurrentPrice;
    }

    private static bool IsBtcLeveragedPosition(LeveragedPositionDetails leveraged)
    {
        return leveraged.CollateralAssetType == LeveragedPositionCollateralAssetType.Btc
            || string.IsNullOrWhiteSpace(leveraged.Symbol)
            || leveraged.Symbol.StartsWith("BTC", StringComparison.OrdinalIgnoreCase);
    }

    private static AssetDTO MapToDto(AssetEntity entity)
    {
        var asset = entity.AsDomainObject();

        return asset.Details switch
        {
            BasicAssetDetails basic => MapBasicAsset(entity, asset, basic),
            RealEstateAssetDetails realEstate => MapRealEstateAsset(entity, asset, realEstate),
            LeveragedPositionDetails leveraged => MapLeveragedPosition(entity, asset, leveraged),
            BtcLoanDetails btcLoan => MapBtcLoan(entity, asset, btcLoan),
            BtcLendingDetails btcLending => MapBtcLending(entity, asset, btcLending),
            LiquidityPoolDetails lp => MapLiquidityPool(entity, asset, lp),
            _ => CreateBaseDto(entity, asset)
        };
    }

    private static AssetDTO CreateBaseDto(AssetEntity entity, Asset asset)
    {
        return new AssetDTO
        {
            Id = entity.Id.ToString(),
            Name = entity.Name,
            AssetTypeId = entity.AssetTypeId,
            AssetTypeName = ((AssetTypes)entity.AssetTypeId).ToString(),
            Icon = entity.Icon ?? string.Empty,
            IncludeInNetWorth = entity.IncludeInNetWorth,
            Visible = entity.Visible,
            LastPriceUpdateAt = entity.LastPriceUpdateAt,
            CreatedAt = entity.CreatedAt,
            DisplayOrder = entity.DisplayOrder,
            GroupId = entity.GroupId?.ToString(),
            IsSold = entity.IsSold,
            DateSold = entity.DateSold,
            PreviousVisibility = entity.PreviousVisibility,
            CurrentPrice = asset.GetCurrentPrice(),
            CurrentValue = asset.GetCurrentValue(),
            CurrencyCode = asset.GetCurrencyCode()
        };
    }

    private static AssetDTO MapBasicAsset(AssetEntity entity, Asset asset, BasicAssetDetails basic)
    {
        var dto = CreateBaseDto(entity, asset);
        decimal? pnl = null;
        decimal? pnlPercentage = null;

        if (basic.AcquisitionPrice.HasValue)
        {
            pnl = basic.CalculatePnL();
            pnlPercentage = basic.CalculatePnLPercentage();
        }

        return dto with
        {
            Quantity = basic.Quantity,
            Symbol = basic.Symbol,
            PriceSourceId = (int)basic.PriceSource,
            AcquisitionDate = basic.AcquisitionDate,
            AcquisitionPrice = basic.AcquisitionPrice,
            PnL = pnl,
            PnLPercentage = pnlPercentage
        };
    }

    private static AssetDTO MapRealEstateAsset(AssetEntity entity, Asset asset, RealEstateAssetDetails realEstate)
    {
        var dto = CreateBaseDto(entity, asset);
        decimal? pnl = null;
        decimal? pnlPercentage = null;

        if (realEstate.AcquisitionPrice.HasValue)
        {
            pnl = realEstate.CalculatePnL();
            pnlPercentage = realEstate.CalculatePnLPercentage();
        }

        return dto with
        {
            Address = realEstate.Address,
            MonthlyRentalIncome = realEstate.MonthlyRentalIncome,
            AcquisitionDate = realEstate.AcquisitionDate,
            AcquisitionPrice = realEstate.AcquisitionPrice,
            PnL = pnl,
            PnLPercentage = pnlPercentage
        };
    }

    private static AssetDTO MapLeveragedPosition(AssetEntity entity, Asset asset, LeveragedPositionDetails leveraged)
    {
        var dto = CreateBaseDto(entity, asset);

        return dto with
        {
            Collateral = leveraged.Collateral,
            EntryPrice = leveraged.EntryPrice,
            Leverage = leveraged.Leverage,
            LiquidationPrice = leveraged.LiquidationPrice,
            IsLong = leveraged.IsLong,
            Symbol = leveraged.Symbol,
            PriceSourceId = (int)leveraged.PriceSource,
            PnL = leveraged.CalculatePnL(leveraged.CurrentPrice),
            PnLPercentage = leveraged.CalculatePnLPercentage(leveraged.CurrentPrice),
            DistanceToLiquidation = leveraged.CalculateDistanceToLiquidation(leveraged.CurrentPrice),
            IsAtRisk = leveraged.IsAtRisk(leveraged.CurrentPrice),
            PositionSize = leveraged.PositionSize,
            CurrentBtcValue = leveraged.CollateralAssetType == LeveragedPositionCollateralAssetType.Btc
                ? leveraged.CalculateCurrentBtcValue(leveraged.CurrentPrice)
                : null,
            InputModeId = (int)leveraged.InputMode,
            CollateralAssetTypeId = (int)leveraged.CollateralAssetType,
            ContractCount = leveraged.ContractCount,
            ContractSizeUsd = leveraged.ContractSizeUsd
        };
    }

    private static AssetDTO MapBtcLoan(AssetEntity entity, Asset asset, BtcLoanDetails btcLoan)
    {
        var dto = CreateBaseDto(entity, asset);
        var snapshot = btcLoan.Snapshots.MaxBy(s => s.EffectiveDate);
        decimal? currentLtv = null;
        int? loanHealthStatusId = null;
        string? loanHealthStatusName = null;
        decimal? distanceToLiquidationLtv = null;

        var currentBtcPriceInLoanCurrency = snapshot?.CurrentBtcPriceInLoanCurrency ?? btcLoan.CurrentBtcPriceInLoanCurrency;

        if (currentBtcPriceInLoanCurrency > 0)
        {
            currentLtv = btcLoan.CalculateCurrentLtv(currentBtcPriceInLoanCurrency);
            var healthStatus = btcLoan.CalculateHealthStatus(currentBtcPriceInLoanCurrency);
            loanHealthStatusId = (int)healthStatus;
            loanHealthStatusName = healthStatus.ToString();
            distanceToLiquidationLtv = btcLoan.CalculateDistanceToLiquidation(currentBtcPriceInLoanCurrency);
        }

        var orderedSnapshots = btcLoan.Snapshots
            .OrderBy(s => s.EffectiveDate)
            .ToList();
        var initialEffectiveDate = orderedSnapshots.FirstOrDefault()?.EffectiveDate;
        var snapshotDtos = orderedSnapshots
            .Select(s => MapLoanStateSnapshot(s, s.EffectiveDate == initialEffectiveDate))
            .ToList()
            .AsReadOnly();

        return dto with
        {
            PlatformName = btcLoan.PlatformName,
            CollateralSats = snapshot?.CollateralSats ?? btcLoan.CollateralSats,
            LoanAmount = snapshot?.LoanAmount ?? btcLoan.LoanAmount,
            Apr = snapshot?.Apr ?? btcLoan.Apr,
            CurrentLtv = currentLtv,
            InitialLtv = btcLoan.InitialLtv,
            LiquidationLtv = snapshot?.LiquidationLtv ?? btcLoan.LiquidationLtv,
            MarginCallLtv = snapshot?.MarginCallLtv ?? btcLoan.MarginCallLtv,
            MarginCallPrice = btcLoan.CalculateMarginCallPrice(),
            Fees = snapshot?.Fees ?? btcLoan.Fees,
            LoanStartDate = btcLoan.LoanStartDate,
            RepaymentDate = snapshot?.RepaymentDate ?? btcLoan.RepaymentDate,
            LoanStatusId = snapshot is not null ? (int)snapshot.Status : (int)btcLoan.Status,
            LoanStatusName = (snapshot?.Status ?? btcLoan.Status).ToString(),
            LoanHealthStatusId = loanHealthStatusId,
            LoanHealthStatusName = loanHealthStatusName,
            AccruedInterest = btcLoan.CalculateAccruedInterest(),
            TotalBorrowed = snapshot?.TotalBorrowed ?? btcLoan.LoanAmount,
            TotalDebt = btcLoan.CalculateTotalDebt(),
            DistanceToLiquidationLtv = distanceToLiquidationLtv,
            DaysUntilRepayment = btcLoan.CalculateDaysUntilRepayment(),
            FixedTotalDebt = snapshot?.FixedTotalDebt ?? btcLoan.FixedTotalDebt,
            HasFixedTotalDebt = (snapshot?.FixedTotalDebt.HasValue).GetValueOrDefault(btcLoan.HasFixedTotalDebt),
            Snapshots = snapshotDtos
        };
    }

    private static AssetDTO MapBtcLending(AssetEntity entity, Asset asset, BtcLendingDetails btcLending)
    {
        var dto = CreateBaseDto(entity, asset);

        return dto with
        {
            AmountLent = btcLending.AmountLent,
            BorrowerOrPlatformName = btcLending.BorrowerOrPlatformName,
            LendingStartDate = btcLending.LendingStartDate,
            Apr = btcLending.Apr,
            EarnedInterest = btcLending.CalculateEarnedInterest(),
            LoanStatusId = (int)btcLending.Status,
            LoanStatusName = btcLending.Status.ToString(),
            DaysUntilRepayment = btcLending.CalculateDaysUntilRepayment(),
            RepaymentDate = btcLending.ExpectedRepaymentDate
        };
    }

    private static AssetDTO MapLiquidityPool(AssetEntity entity, Asset asset, LiquidityPoolDetails lp)
    {
        var dto = CreateBaseDto(entity, asset);

        return dto with
        {
            PoolProtocolId = (int)lp.Protocol,
            PoolNetworkId = (int)lp.Network,
            PositionTokenId = lp.PositionTokenId,
            CustomRpcUrl = lp.CustomRpcUrl,
            Token0Symbol = lp.Token0Symbol,
            Token1Symbol = lp.Token1Symbol,
            Token0Address = lp.Token0Address,
            Token1Address = lp.Token1Address,
            Token0Decimals = lp.Token0Decimals,
            Token1Decimals = lp.Token1Decimals,
            FeeTierBps = lp.FeeTierBps,
            TickLower = lp.TickLower,
            TickUpper = lp.TickUpper,
            CurrentTick = lp.CurrentTick,
            PriceLower = lp.PriceLower,
            PriceUpper = lp.PriceUpper,
            InvertPriceDisplay = lp.InvertPriceDisplay,
            LiquidityRaw = lp.LiquidityRaw,
            Token0Amount = lp.Token0Amount,
            Token1Amount = lp.Token1Amount,
            UncollectedFees0 = lp.UncollectedFees0,
            UncollectedFees1 = lp.UncollectedFees1,
            Token0PriceUsd = lp.Token0PriceUsd,
            Token1PriceUsd = lp.Token1PriceUsd,
            PositionValue = lp.PositionValue,
            UncollectedFeesValue = lp.UncollectedFeesValue,
            RealizedFeesValue = lp.RealizedFeesValue,
            IncludeUncollectedFeesInValue = lp.IncludeUncollectedFeesInValue,
            RangeStatusId = (int)lp.RangeStatus,
            RangePositionPercent = lp.RangePositionPercent,
            InitialDepositValue = lp.InitialDepositValue,
            InitialToken0Amount = lp.InitialToken0Amount,
            InitialToken1Amount = lp.InitialToken1Amount,
            OpenedDate = lp.OpenedDate,
            PnL = lp.CalculatePnL(),
            PnLPercentage = lp.CalculatePnLPercentage(),
            HodlValue = lp.CalculateHodlValue(),
            ImpermanentLoss = lp.CalculateImpermanentLoss(),
            ImpermanentLossPercentage = lp.CalculateImpermanentLossPercentage(),
            EstimatedFeeApr = lp.CalculateEstimatedFeeApr()
        };
    }

    public Task<IReadOnlyList<LoanStateSnapshotDTO>> GetLoanStateTimelineAsync(string assetId)
    {
        var entity = _localDatabase.GetAssets().FindById(new LiteDB.ObjectId(assetId));
        if (entity is null)
            return Task.FromResult<IReadOnlyList<LoanStateSnapshotDTO>>(new List<LoanStateSnapshotDTO>().AsReadOnly());

        var asset = entity.AsDomainObject();
        if (asset.Details is not BtcLoanDetails btcLoan)
            return Task.FromResult<IReadOnlyList<LoanStateSnapshotDTO>>(new List<LoanStateSnapshotDTO>().AsReadOnly());

        var orderedSnapshots = btcLoan.Snapshots
            .OrderBy(s => s.EffectiveDate)
            .ToList();
        var initialEffectiveDate = orderedSnapshots.FirstOrDefault()?.EffectiveDate;

        var dtos = orderedSnapshots
            .Select(s => MapLoanStateSnapshot(s, s.EffectiveDate == initialEffectiveDate))
            .ToList()
            .AsReadOnly();

        return Task.FromResult<IReadOnlyList<LoanStateSnapshotDTO>>(dtos);
    }

    public Task<LoanStateDTO?> GetLatestLoanStateAsync(string assetId)
    {
        var entity = _localDatabase.GetAssets().FindById(new LiteDB.ObjectId(assetId));
        if (entity is null)
            return Task.FromResult<LoanStateDTO?>(null);

        var asset = entity.AsDomainObject();
        if (asset.Details is not BtcLoanDetails btcLoan)
            return Task.FromResult<LoanStateDTO?>(null);

        var latestSnapshot = btcLoan.Snapshots.MaxBy(s => s.EffectiveDate);
        if (latestSnapshot is null)
            return Task.FromResult<LoanStateDTO?>(null);

        return Task.FromResult<LoanStateDTO?>(new LoanStateDTO
        {
            AssetId = asset.Id.Value,
            AssetName = asset.Name.Value,
            PlatformName = latestSnapshot.PlatformName,
            CollateralSats = latestSnapshot.CollateralSats,
            LoanAmount = latestSnapshot.LoanAmount,
            CurrencyCode = latestSnapshot.CurrencyCode,
            Apr = latestSnapshot.Apr,
            InitialLtv = latestSnapshot.InitialLtv,
            LiquidationLtv = latestSnapshot.LiquidationLtv,
            MarginCallLtv = latestSnapshot.MarginCallLtv,
            Fees = latestSnapshot.Fees,
            LoanStartDate = latestSnapshot.LoanStartDate,
            RepaymentDate = latestSnapshot.RepaymentDate,
            StatusId = (int)latestSnapshot.Status,
            CurrentBtcPriceInLoanCurrency = latestSnapshot.CurrentBtcPriceInLoanCurrency,
            FixedTotalDebt = latestSnapshot.FixedTotalDebt,
            TotalBorrowed = latestSnapshot.TotalBorrowed,
            InterestAccruedUntilDate = latestSnapshot.InterestAccruedUntilDate,
            EffectiveDate = latestSnapshot.EffectiveDate,
            Note = latestSnapshot.Note
        });
    }

    private static LoanStateSnapshotDTO MapLoanStateSnapshot(LoanStateSnapshot snapshot, bool isInitial)
    {
        return new LoanStateSnapshotDTO
        {
            PlatformName = snapshot.PlatformName,
            CollateralSats = snapshot.CollateralSats,
            LoanAmount = snapshot.LoanAmount,
            CurrencyCode = snapshot.CurrencyCode,
            Apr = snapshot.Apr,
            InitialLtv = snapshot.InitialLtv,
            LiquidationLtv = snapshot.LiquidationLtv,
            MarginCallLtv = snapshot.MarginCallLtv,
            Fees = snapshot.Fees,
            LoanStartDate = snapshot.LoanStartDate,
            RepaymentDate = snapshot.RepaymentDate,
            StatusId = (int)snapshot.Status,
            CurrentBtcPriceInLoanCurrency = snapshot.CurrentBtcPriceInLoanCurrency,
            FixedTotalDebt = snapshot.FixedTotalDebt,
            TotalBorrowed = snapshot.TotalBorrowed,
            InterestAccruedUntilDate = snapshot.InterestAccruedUntilDate,
            EffectiveDate = snapshot.EffectiveDate,
            Note = snapshot.Note,
            IsInitial = isInitial
        };
    }

    public Task<IReadOnlyList<AssetGroupDTO>> GetAssetGroupsAsync()
    {
        var entities = _localDatabase.GetAssetGroups()
            .FindAll()
            .OrderBy(x => x.DisplayOrder)
            .ToList();

        var dtos = entities.Select(e => new AssetGroupDTO
        {
            Id = e.Id.ToString(),
            Name = e.Name,
            Description = e.Description,
            DisplayOrder = e.DisplayOrder
        }).ToList();

        return Task.FromResult<IReadOnlyList<AssetGroupDTO>>(dtos);
    }
}
