using System.Text.Json;
using System.Linq;
using System.Globalization;
using Valt.Core.Modules.Assets;
using Valt.Core.Modules.Assets.Details;

namespace Valt.Infra.Modules.Assets;

/// <summary>
/// Centralized serialization for asset details DTOs.
/// </summary>
internal static class AssetDetailsSerializer
{
    public static TDto Deserialize<TDto>(string json, string typeName) where TDto : class
    {
        return JsonSerializer.Deserialize<TDto>(json)
            ?? throw new InvalidOperationException($"Failed to deserialize {typeName}");
    }

    public static IAssetDetails DeserializeDetails(AssetTypes assetType, string json)
    {
        return assetType switch
        {
            AssetTypes.Stock or AssetTypes.Etf or AssetTypes.Crypto or AssetTypes.Commodity or AssetTypes.Custom
                => DeserializeBasicAsset(assetType, json),
            AssetTypes.RealEstate => DeserializeRealEstate(json),
            AssetTypes.LeveragedPosition => DeserializeLeveragedPosition(json),
            AssetTypes.BtcLoan => DeserializeBtcLoan(json),
            AssetTypes.BtcLending => DeserializeBtcLending(json),
            AssetTypes.LiquidityPool => DeserializeLiquidityPool(json),
            _ => throw new NotSupportedException($"Asset type {assetType} is not supported")
        };
    }

    public static BasicAssetDetails DeserializeBasicAsset(AssetTypes assetType, string json)
    {
        var dto = Deserialize<BasicAssetDetailsDto>(json, nameof(BasicAssetDetails));
        return new BasicAssetDetails(
            assetType,
            dto.Quantity,
            dto.Symbol,
            (AssetPriceSource)dto.PriceSourceId,
            dto.CurrentPrice,
            dto.CurrencyCode,
            string.IsNullOrEmpty(dto.AcquisitionDate) ? null : DateOnly.Parse(dto.AcquisitionDate),
            dto.AcquisitionPrice);
    }

    public static RealEstateAssetDetails DeserializeRealEstate(string json)
    {
        var dto = Deserialize<RealEstateAssetDetailsDto>(json, nameof(RealEstateAssetDetails));
        return new RealEstateAssetDetails(
            dto.CurrentValue,
            dto.CurrencyCode,
            dto.Address,
            dto.MonthlyRentalIncome,
            string.IsNullOrEmpty(dto.AcquisitionDate) ? null : DateOnly.Parse(dto.AcquisitionDate),
            dto.AcquisitionPrice);
    }

    public static LeveragedPositionDetails DeserializeLeveragedPosition(string json)
    {
        var dto = Deserialize<LeveragedPositionDetailsDto>(json, nameof(LeveragedPositionDetails));
        return new LeveragedPositionDetails(
            dto.Collateral,
            dto.EntryPrice,
            dto.Leverage,
            dto.LiquidationPrice,
            dto.CurrentPrice,
            dto.CurrencyCode,
            dto.Symbol,
            (AssetPriceSource)dto.PriceSourceId,
            dto.IsLong,
            (LeveragedPositionInputMode)dto.InputMode,
            (LeveragedPositionCollateralAssetType)dto.CollateralAssetType,
            dto.ContractCount,
            dto.ContractSizeUsd);
    }

    public static BtcLoanDetails DeserializeBtcLoan(string json)
    {
        var dto = JsonSerializer.Deserialize<BtcLoanDetailsDto>(json)
                  ?? throw new InvalidOperationException("Failed to deserialize BtcLoanDetails");

        var startDate = string.IsNullOrEmpty(dto.LoanStartDate)
            ? DateOnly.FromDateTime(DateTime.UtcNow)
            : DateOnly.Parse(dto.LoanStartDate);

        var repaymentDate = string.IsNullOrEmpty(dto.RepaymentDate)
            ? (DateOnly?)null
            : DateOnly.Parse(dto.RepaymentDate);

        var snapshots = dto.Snapshots?
            .Select(MapDtoToSnapshot)
            .ToList() ?? new List<LoanStateSnapshot>();

        if (snapshots.Count == 0)
        {
            var seededTotalDebt = dto.FixedTotalDebt ?? (dto.LoanAmount + dto.Fees);
            var seededInterest = Math.Max(0m, seededTotalDebt - dto.LoanAmount - dto.Fees);

            snapshots.Add(new LoanStateSnapshot(
                effectiveDate: startDate,
                platformName: dto.PlatformName ?? string.Empty,
                collateralSats: dto.CollateralSats,
                loanAmount: dto.LoanAmount,
                currencyCode: dto.CurrencyCode,
                apr: dto.Apr,
                initialLtv: dto.InitialLtv,
                liquidationLtv: dto.LiquidationLtv,
                marginCallLtv: dto.MarginCallLtv,
                fees: dto.Fees,
                loanStartDate: startDate,
                repaymentDate: repaymentDate,
                status: (LoanStatus)dto.StatusId,
                currentBtcPriceInLoanCurrency: dto.CurrentBtcPrice,
                fixedTotalDebt: dto.FixedTotalDebt,
                totalBorrowed: dto.LoanAmount,
                interestAccruedUntilDate: seededInterest,
                note: null));
        }

        return new BtcLoanDetails(
            dto.PlatformName ?? string.Empty,
            dto.CollateralSats,
            dto.LoanAmount,
            dto.CurrencyCode,
            dto.Apr,
            dto.InitialLtv,
            dto.LiquidationLtv,
            dto.MarginCallLtv,
            dto.Fees,
            startDate,
            repaymentDate,
            (LoanStatus)dto.StatusId,
            dto.CurrentBtcPrice,
            dto.FixedTotalDebt,
            snapshots);
    }

    public static BtcLendingDetails DeserializeBtcLending(string json)
    {
        var dto = Deserialize<BtcLendingDetailsDto>(json, nameof(BtcLendingDetails));
        return new BtcLendingDetails(
            dto.AmountLent,
            dto.CurrencyCode,
            dto.Apr,
            string.IsNullOrEmpty(dto.ExpectedRepaymentDate) ? null : DateOnly.Parse(dto.ExpectedRepaymentDate),
            dto.BorrowerOrPlatformName ?? string.Empty,
            string.IsNullOrEmpty(dto.LendingStartDate) ? DateOnly.FromDateTime(DateTime.UtcNow) : DateOnly.Parse(dto.LendingStartDate),
            (LoanStatus)dto.StatusId);
    }

    public static LiquidityPoolDetails DeserializeLiquidityPool(string json)
    {
        var dto = Deserialize<LiquidityPoolDetailsDto>(json, nameof(LiquidityPoolDetails));
        return new LiquidityPoolDetails(
            protocol: (LiquidityPoolProtocol)dto.ProtocolId,
            network: (LiquidityPoolNetwork)dto.NetworkId,
            positionTokenId: dto.PositionTokenId,
            currencyCode: string.IsNullOrWhiteSpace(dto.CurrencyCode) ? "USD" : dto.CurrencyCode,
            includeUncollectedFeesInValue: dto.IncludeUncollectedFeesInValue,
            customRpcUrl: dto.CustomRpcUrl,
            initialDepositValue: dto.InitialDepositValue,
            initialToken0Amount: dto.InitialToken0Amount,
            initialToken1Amount: dto.InitialToken1Amount,
            openedDate: string.IsNullOrEmpty(dto.OpenedDate) ? null : DateOnly.Parse(dto.OpenedDate),
            realizedFeesValue: dto.RealizedFeesValue,
            token0Symbol: dto.Token0Symbol ?? string.Empty,
            token1Symbol: dto.Token1Symbol ?? string.Empty,
            token0Address: dto.Token0Address ?? string.Empty,
            token1Address: dto.Token1Address ?? string.Empty,
            token0Decimals: dto.Token0Decimals,
            token1Decimals: dto.Token1Decimals,
            feeTierBps: dto.FeeTierBps,
            tickLower: dto.TickLower,
            tickUpper: dto.TickUpper,
            currentTick: dto.CurrentTick,
            priceLower: dto.PriceLower,
            priceUpper: dto.PriceUpper,
            currentPrice: dto.CurrentPrice,
            invertPriceDisplay: dto.InvertPriceDisplay,
            liquidityRaw: dto.LiquidityRaw ?? "0",
            token0Amount: dto.Token0Amount,
            token1Amount: dto.Token1Amount,
            uncollectedFees0: dto.UncollectedFees0,
            uncollectedFees1: dto.UncollectedFees1,
            token0PriceUsd: dto.Token0PriceUsd,
            token1PriceUsd: dto.Token1PriceUsd);
    }

    public static string Serialize(IAssetDetails details)
    {
        return details switch
        {
            BasicAssetDetails basic => SerializeBasicAsset(basic),
            RealEstateAssetDetails realEstate => SerializeRealEstate(realEstate),
            LeveragedPositionDetails leveraged => SerializeLeveragedPosition(leveraged),
            BtcLoanDetails btcLoan => SerializeBtcLoan(btcLoan),
            BtcLendingDetails btcLending => SerializeBtcLending(btcLending),
            LiquidityPoolDetails lp => SerializeLiquidityPool(lp),
            _ => throw new NotSupportedException($"Asset details type {details.GetType().Name} is not supported")
        };
    }

    private static string SerializeBasicAsset(BasicAssetDetails details)
    {
        var dto = new BasicAssetDetailsDto
        {
            Quantity = details.Quantity,
            Symbol = details.Symbol,
            PriceSourceId = (int)details.PriceSource,
            CurrentPrice = details.CurrentPrice,
            CurrencyCode = details.CurrencyCode,
            AcquisitionDate = details.AcquisitionDate?.ToString("O"),
            AcquisitionPrice = details.AcquisitionPrice
        };
        return JsonSerializer.Serialize(dto);
    }

    private static string SerializeRealEstate(RealEstateAssetDetails details)
    {
        var dto = new RealEstateAssetDetailsDto
        {
            CurrentValue = details.CurrentValue,
            CurrencyCode = details.CurrencyCode,
            Address = details.Address,
            MonthlyRentalIncome = details.MonthlyRentalIncome,
            AcquisitionDate = details.AcquisitionDate?.ToString("O"),
            AcquisitionPrice = details.AcquisitionPrice
        };
        return JsonSerializer.Serialize(dto);
    }

    private static string SerializeLeveragedPosition(LeveragedPositionDetails details)
    {
        var dto = new LeveragedPositionDetailsDto
        {
            Collateral = details.Collateral,
            EntryPrice = details.EntryPrice,
            Leverage = details.Leverage,
            LiquidationPrice = details.LiquidationPrice,
            CurrentPrice = details.CurrentPrice,
            CurrencyCode = details.CurrencyCode,
            Symbol = details.Symbol,
            PriceSourceId = (int)details.PriceSource,
            IsLong = details.IsLong,
            InputMode = (int)details.InputMode,
            CollateralAssetType = (int)details.CollateralAssetType,
            ContractCount = details.ContractCount,
            ContractSizeUsd = details.ContractSizeUsd
        };
        return JsonSerializer.Serialize(dto);
    }

    private static string SerializeBtcLoan(BtcLoanDetails details)
    {
        var dto = new BtcLoanDetailsDto
        {
            PlatformName = details.PlatformName,
            CollateralSats = details.CollateralSats,
            LoanAmount = details.LoanAmount,
            CurrencyCode = details.CurrencyCode,
            Apr = details.Apr,
            InitialLtv = details.InitialLtv,
            LiquidationLtv = details.LiquidationLtv,
            MarginCallLtv = details.MarginCallLtv,
            Fees = details.Fees,
            LoanStartDate = details.LoanStartDate.ToString("O"),
            RepaymentDate = details.RepaymentDate?.ToString("O"),
            StatusId = (int)details.Status,
            CurrentBtcPrice = details.CurrentBtcPriceInLoanCurrency,
            FixedTotalDebt = details.FixedTotalDebt,
            Snapshots = details.Snapshots.Select(MapSnapshotToDto).ToList()
        };
        return JsonSerializer.Serialize(dto);
    }

    private static string SerializeBtcLending(BtcLendingDetails details)
    {
        var dto = new BtcLendingDetailsDto
        {
            AmountLent = details.AmountLent,
            CurrencyCode = details.CurrencyCode,
            Apr = details.Apr,
            ExpectedRepaymentDate = details.ExpectedRepaymentDate?.ToString("O"),
            BorrowerOrPlatformName = details.BorrowerOrPlatformName,
            LendingStartDate = details.LendingStartDate.ToString("O"),
            StatusId = (int)details.Status
        };
        return JsonSerializer.Serialize(dto);
    }

    private static string SerializeLiquidityPool(LiquidityPoolDetails details)
    {
        var dto = new LiquidityPoolDetailsDto
        {
            ProtocolId = (int)details.Protocol,
            NetworkId = (int)details.Network,
            PositionTokenId = details.PositionTokenId,
            CustomRpcUrl = details.CustomRpcUrl,
            CurrencyCode = details.CurrencyCode,
            IncludeUncollectedFeesInValue = details.IncludeUncollectedFeesInValue,
            InitialDepositValue = details.InitialDepositValue,
            InitialToken0Amount = details.InitialToken0Amount,
            InitialToken1Amount = details.InitialToken1Amount,
            OpenedDate = details.OpenedDate?.ToString("O"),
            RealizedFeesValue = details.RealizedFeesValue,
            Token0Symbol = details.Token0Symbol,
            Token1Symbol = details.Token1Symbol,
            Token0Address = details.Token0Address,
            Token1Address = details.Token1Address,
            Token0Decimals = details.Token0Decimals,
            Token1Decimals = details.Token1Decimals,
            FeeTierBps = details.FeeTierBps,
            TickLower = details.TickLower,
            TickUpper = details.TickUpper,
            CurrentTick = details.CurrentTick,
            PriceLower = details.PriceLower,
            PriceUpper = details.PriceUpper,
            CurrentPrice = details.CurrentPrice,
            InvertPriceDisplay = details.InvertPriceDisplay,
            LiquidityRaw = details.LiquidityRaw,
            Token0Amount = details.Token0Amount,
            Token1Amount = details.Token1Amount,
            UncollectedFees0 = details.UncollectedFees0,
            UncollectedFees1 = details.UncollectedFees1,
            Token0PriceUsd = details.Token0PriceUsd,
            Token1PriceUsd = details.Token1PriceUsd
        };
        return JsonSerializer.Serialize(dto);
    }

    private static LoanStateSnapshot MapDtoToSnapshot(LoanStateSnapshotDto dto)
    {
        if (string.IsNullOrEmpty(dto.EffectiveDate))
            throw new InvalidOperationException("LoanStateSnapshot.EffectiveDate is required");

        if (string.IsNullOrEmpty(dto.LoanStartDate))
            throw new InvalidOperationException("LoanStateSnapshot.LoanStartDate is required");

        var effectiveDate = DateOnly.ParseExact(dto.EffectiveDate, "O", CultureInfo.InvariantCulture, DateTimeStyles.None);
        var loanStartDate = DateOnly.ParseExact(dto.LoanStartDate, "O", CultureInfo.InvariantCulture, DateTimeStyles.None);
        var repaymentDate = string.IsNullOrEmpty(dto.RepaymentDate)
            ? (DateOnly?)null
            : DateOnly.ParseExact(dto.RepaymentDate, "O", CultureInfo.InvariantCulture, DateTimeStyles.None);

        var hasNewFields = dto.TotalBorrowed.HasValue || dto.InterestAccruedUntilDate.HasValue;

        if (!hasNewFields && dto.CurrentTotalDebt.HasValue)
        {
            return new LoanStateSnapshot(
                platformName: dto.PlatformName ?? string.Empty,
                collateralSats: dto.CollateralSats,
                loanAmount: dto.LoanAmount,
                currencyCode: dto.CurrencyCode,
                apr: dto.Apr,
                initialLtv: dto.InitialLtv,
                liquidationLtv: dto.LiquidationLtv,
                marginCallLtv: dto.MarginCallLtv,
                fees: dto.Fees,
                loanStartDate: loanStartDate,
                repaymentDate: repaymentDate,
                status: (LoanStatus)dto.StatusId,
                currentBtcPriceInLoanCurrency: dto.CurrentBtcPrice,
                fixedTotalDebt: dto.FixedTotalDebt,
                currentTotalDebt: dto.CurrentTotalDebt.Value,
                effectiveDate: effectiveDate,
                note: dto.Note);
        }

        return new LoanStateSnapshot(
            platformName: dto.PlatformName ?? string.Empty,
            collateralSats: dto.CollateralSats,
            loanAmount: dto.LoanAmount,
            currencyCode: dto.CurrencyCode,
            apr: dto.Apr,
            initialLtv: dto.InitialLtv,
            liquidationLtv: dto.LiquidationLtv,
            marginCallLtv: dto.MarginCallLtv,
            fees: dto.Fees,
            loanStartDate: loanStartDate,
            repaymentDate: repaymentDate,
            status: (LoanStatus)dto.StatusId,
            currentBtcPriceInLoanCurrency: dto.CurrentBtcPrice,
            fixedTotalDebt: dto.FixedTotalDebt,
            totalBorrowed: dto.TotalBorrowed ?? 0m,
            interestAccruedUntilDate: dto.InterestAccruedUntilDate ?? 0m,
            effectiveDate: effectiveDate,
            note: dto.Note);
    }

    private static LoanStateSnapshotDto MapSnapshotToDto(LoanStateSnapshot snapshot)
    {
        return new LoanStateSnapshotDto
        {
            EffectiveDate = snapshot.EffectiveDate.ToString("O"),
            PlatformName = snapshot.PlatformName,
            CollateralSats = snapshot.CollateralSats,
            LoanAmount = snapshot.LoanAmount,
            CurrencyCode = snapshot.CurrencyCode,
            Apr = snapshot.Apr,
            InitialLtv = snapshot.InitialLtv,
            LiquidationLtv = snapshot.LiquidationLtv,
            MarginCallLtv = snapshot.MarginCallLtv,
            Fees = snapshot.Fees,
            LoanStartDate = snapshot.LoanStartDate.ToString("O"),
            RepaymentDate = snapshot.RepaymentDate?.ToString("O"),
            StatusId = (int)snapshot.Status,
            CurrentBtcPrice = snapshot.CurrentBtcPriceInLoanCurrency,
            FixedTotalDebt = snapshot.FixedTotalDebt,
            TotalBorrowed = snapshot.TotalBorrowed,
            InterestAccruedUntilDate = snapshot.InterestAccruedUntilDate,
            Note = snapshot.Note
        };
    }
}

// DTOs for JSON serialization
internal class BasicAssetDetailsDto
{
    public decimal Quantity { get; set; }
    public string? Symbol { get; set; }
    public int PriceSourceId { get; set; }
    public decimal CurrentPrice { get; set; }
    public string CurrencyCode { get; set; } = null!;
    public string? AcquisitionDate { get; set; }
    public decimal? AcquisitionPrice { get; set; }
}

internal class RealEstateAssetDetailsDto
{
    public decimal CurrentValue { get; set; }
    public string CurrencyCode { get; set; } = null!;
    public string? Address { get; set; }
    public decimal? MonthlyRentalIncome { get; set; }
    public string? AcquisitionDate { get; set; }
    public decimal? AcquisitionPrice { get; set; }
}

internal class LeveragedPositionDetailsDto
{
    public decimal Collateral { get; set; }
    public decimal EntryPrice { get; set; }
    public decimal Leverage { get; set; }
    public decimal LiquidationPrice { get; set; }
    public decimal CurrentPrice { get; set; }
    public string CurrencyCode { get; set; } = null!;
    public string? Symbol { get; set; }
    public int PriceSourceId { get; set; }
    public bool IsLong { get; set; }
    public int InputMode { get; set; }
    public int CollateralAssetType { get; set; }
    public decimal ContractCount { get; set; }
    public decimal ContractSizeUsd { get; set; }
}

internal class BtcLoanDetailsDto
{
    public string? PlatformName { get; set; }
    public long CollateralSats { get; set; }
    public decimal LoanAmount { get; set; }
    public string CurrencyCode { get; set; } = null!;
    public decimal Apr { get; set; }
    public decimal InitialLtv { get; set; }
    public decimal LiquidationLtv { get; set; }
    public decimal MarginCallLtv { get; set; }
    public decimal Fees { get; set; }
    public string? LoanStartDate { get; set; }
    public string? RepaymentDate { get; set; }
    public int StatusId { get; set; }
    public decimal CurrentBtcPrice { get; set; }
    public decimal? FixedTotalDebt { get; set; }
    public List<LoanStateSnapshotDto>? Snapshots { get; set; }
}

internal class LoanStateSnapshotDto
{
    public string? EffectiveDate { get; set; }
    public string? PlatformName { get; set; }
    public long CollateralSats { get; set; }
    public decimal LoanAmount { get; set; }
    public string CurrencyCode { get; set; } = null!;
    public decimal Apr { get; set; }
    public decimal InitialLtv { get; set; }
    public decimal LiquidationLtv { get; set; }
    public decimal MarginCallLtv { get; set; }
    public decimal Fees { get; set; }
    public string? LoanStartDate { get; set; }
    public string? RepaymentDate { get; set; }
    public int StatusId { get; set; }
    public decimal CurrentBtcPrice { get; set; }
    public decimal? FixedTotalDebt { get; set; }
    public decimal? TotalBorrowed { get; set; }
    public decimal? InterestAccruedUntilDate { get; set; }
    public decimal? CurrentTotalDebt { get; set; }
    public string? Note { get; set; }
}

internal class BtcLendingDetailsDto
{
    public decimal AmountLent { get; set; }
    public string CurrencyCode { get; set; } = null!;
    public decimal Apr { get; set; }
    public string? ExpectedRepaymentDate { get; set; }
    public string? BorrowerOrPlatformName { get; set; }
    public string? LendingStartDate { get; set; }
    public int StatusId { get; set; }
}

internal class LiquidityPoolDetailsDto
{
    public int ProtocolId { get; set; }
    public int NetworkId { get; set; }
    public string PositionTokenId { get; set; } = string.Empty;
    public string? CustomRpcUrl { get; set; }
    public string CurrencyCode { get; set; } = "USD";
    public bool IncludeUncollectedFeesInValue { get; set; } = true;
    public decimal? InitialDepositValue { get; set; }
    public decimal? InitialToken0Amount { get; set; }
    public decimal? InitialToken1Amount { get; set; }
    public string? OpenedDate { get; set; }
    public decimal RealizedFeesValue { get; set; }
    public string? Token0Symbol { get; set; }
    public string? Token1Symbol { get; set; }
    public string? Token0Address { get; set; }
    public string? Token1Address { get; set; }
    public int Token0Decimals { get; set; } = 18;
    public int Token1Decimals { get; set; } = 18;
    public int FeeTierBps { get; set; }
    public int TickLower { get; set; }
    public int TickUpper { get; set; }
    public int CurrentTick { get; set; }
    public decimal PriceLower { get; set; }
    public decimal PriceUpper { get; set; }
    public decimal CurrentPrice { get; set; }
    public bool InvertPriceDisplay { get; set; }
    public string? LiquidityRaw { get; set; }
    public decimal Token0Amount { get; set; }
    public decimal Token1Amount { get; set; }
    public decimal UncollectedFees0 { get; set; }
    public decimal UncollectedFees1 { get; set; }
    public decimal Token0PriceUsd { get; set; }
    public decimal Token1PriceUsd { get; set; }
}
