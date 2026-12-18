namespace Valt.Core.Modules.Assets.Details;

/// <summary>
/// Asset details for concentrated liquidity pool positions (e.g., Uniswap V3, Uniswap V4).
/// </summary>
public sealed class LiquidityPoolDetails : IAssetDetails
{
    public AssetTypes AssetType => AssetTypes.LiquidityPool;

    // Configuration (identity & user inputs)
    public LiquidityPoolProtocol Protocol { get; }
    public LiquidityPoolNetwork Network { get; }
    public string PositionTokenId { get; }
    public string? CustomRpcUrl { get; }
    public string CurrencyCode { get; }
    public bool IncludeUncollectedFeesInValue { get; }

    // Optional analytics inputs
    public decimal? InitialDepositValue { get; }
    public decimal? InitialToken0Amount { get; }
    public decimal? InitialToken1Amount { get; }
    public DateOnly? OpenedDate { get; }
    public decimal RealizedFeesValue { get; }

    // On-chain cached state
    public string Token0Symbol { get; }
    public string Token1Symbol { get; }
    public string Token0Address { get; }
    public string Token1Address { get; }
    public int Token0Decimals { get; }
    public int Token1Decimals { get; }
    public int FeeTierBps { get; }
    public int TickLower { get; }
    public int TickUpper { get; }
    public int CurrentTick { get; }
    public decimal PriceLower { get; }
    public decimal PriceUpper { get; }
    public decimal CurrentPrice { get; }
    public bool InvertPriceDisplay { get; }
    public string LiquidityRaw { get; }
    public decimal Token0Amount { get; }
    public decimal Token1Amount { get; }
    public decimal UncollectedFees0 { get; }
    public decimal UncollectedFees1 { get; }
    public decimal Token0PriceUsd { get; }
    public decimal Token1PriceUsd { get; }

    public decimal PositionValue => Math.Round(Token0Amount * Token0PriceUsd + Token1Amount * Token1PriceUsd, 2);

    public decimal UncollectedFeesValue => Math.Round(UncollectedFees0 * Token0PriceUsd + UncollectedFees1 * Token1PriceUsd, 2);

    public LiquidityPoolRangeStatus RangeStatus
    {
        get
        {
            if (string.IsNullOrWhiteSpace(LiquidityRaw) || LiquidityRaw == "0")
                return LiquidityPoolRangeStatus.Closed;

            if (CurrentTick < TickLower)
                return LiquidityPoolRangeStatus.BelowRange;

            if (CurrentTick >= TickUpper)
                return LiquidityPoolRangeStatus.AboveRange;

            return LiquidityPoolRangeStatus.InRange;
        }
    }

    public decimal RangePositionPercent
    {
        get
        {
            var (displayLow, displayHigh, displayCurrent) = GetDisplayPrices();
            var span = displayHigh - displayLow;
            if (span <= 0)
                return 0;

            var ratio = (displayCurrent - displayLow) / span * 100m;
            return Math.Round(Math.Clamp(ratio, 0m, 100m), 2);
        }
    }

    public LiquidityPoolDetails(
        LiquidityPoolProtocol protocol,
        LiquidityPoolNetwork network,
        string positionTokenId,
        string currencyCode = "USD",
        bool includeUncollectedFeesInValue = true,
        string? customRpcUrl = null,
        decimal? initialDepositValue = null,
        decimal? initialToken0Amount = null,
        decimal? initialToken1Amount = null,
        DateOnly? openedDate = null,
        decimal realizedFeesValue = 0m,
        string token0Symbol = "",
        string token1Symbol = "",
        string token0Address = "",
        string token1Address = "",
        int token0Decimals = 18,
        int token1Decimals = 18,
        int feeTierBps = 0,
        int tickLower = 0,
        int tickUpper = 0,
        int currentTick = 0,
        decimal priceLower = 0m,
        decimal priceUpper = 0m,
        decimal currentPrice = 0m,
        bool invertPriceDisplay = false,
        string liquidityRaw = "0",
        decimal token0Amount = 0m,
        decimal token1Amount = 0m,
        decimal uncollectedFees0 = 0m,
        decimal uncollectedFees1 = 0m,
        decimal token0PriceUsd = 0m,
        decimal token1PriceUsd = 0m)
    {
        if (string.IsNullOrWhiteSpace(positionTokenId))
            throw new ArgumentException("Position token ID is required", nameof(positionTokenId));

        if (string.IsNullOrWhiteSpace(currencyCode))
            throw new ArgumentException("Currency code is required", nameof(currencyCode));

        if (initialDepositValue is < 0)
            throw new ArgumentException("Initial deposit value cannot be negative", nameof(initialDepositValue));

        if (initialToken0Amount is < 0)
            throw new ArgumentException("Initial token 0 amount cannot be negative", nameof(initialToken0Amount));

        if (initialToken1Amount is < 0)
            throw new ArgumentException("Initial token 1 amount cannot be negative", nameof(initialToken1Amount));

        if (realizedFeesValue < 0)
            throw new ArgumentException("Realized fees value cannot be negative", nameof(realizedFeesValue));

        Protocol = protocol;
        Network = network;
        PositionTokenId = positionTokenId.Trim();
        CustomRpcUrl = string.IsNullOrWhiteSpace(customRpcUrl) ? null : customRpcUrl.Trim();
        CurrencyCode = currencyCode.Trim().ToUpperInvariant();
        IncludeUncollectedFeesInValue = includeUncollectedFeesInValue;
        InitialDepositValue = initialDepositValue;
        InitialToken0Amount = initialToken0Amount;
        InitialToken1Amount = initialToken1Amount;
        OpenedDate = openedDate;
        RealizedFeesValue = realizedFeesValue;

        Token0Symbol = token0Symbol;
        Token1Symbol = token1Symbol;
        Token0Address = token0Address;
        Token1Address = token1Address;
        Token0Decimals = token0Decimals;
        Token1Decimals = token1Decimals;
        FeeTierBps = feeTierBps;
        TickLower = tickLower;
        TickUpper = tickUpper;
        CurrentTick = currentTick;
        PriceLower = priceLower;
        PriceUpper = priceUpper;
        CurrentPrice = currentPrice;
        InvertPriceDisplay = invertPriceDisplay;
        LiquidityRaw = string.IsNullOrWhiteSpace(liquidityRaw) ? "0" : liquidityRaw;
        Token0Amount = token0Amount;
        Token1Amount = token1Amount;
        UncollectedFees0 = uncollectedFees0;
        UncollectedFees1 = uncollectedFees1;
        Token0PriceUsd = token0PriceUsd;
        Token1PriceUsd = token1PriceUsd;
    }

    public (decimal Low, decimal High, decimal Current) GetDisplayPrices()
    {
        if (!InvertPriceDisplay)
            return (PriceLower, PriceUpper, CurrentPrice);

        var low = PriceUpper > 0 ? 1m / PriceUpper : 0m;
        var high = PriceLower > 0 ? 1m / PriceLower : 0m;
        var current = CurrentPrice > 0 ? 1m / CurrentPrice : 0m;
        return (low, high, current);
    }

    public decimal CalculateCurrentValue(decimal currentPrice)
    {
        return IncludeUncollectedFeesInValue
            ? PositionValue + UncollectedFeesValue
            : PositionValue;
    }

    public decimal? CalculatePnL()
    {
        if (!InitialDepositValue.HasValue)
            return null;

        return Math.Round(PositionValue + UncollectedFeesValue + RealizedFeesValue - InitialDepositValue.Value, 2);
    }

    public decimal? CalculatePnLPercentage()
    {
        var pnl = CalculatePnL();
        if (!pnl.HasValue || !InitialDepositValue.HasValue || InitialDepositValue.Value == 0)
            return null;

        return Math.Round(pnl.Value / InitialDepositValue.Value * 100m, 2);
    }

    public decimal? CalculateHodlValue()
    {
        if (!InitialToken0Amount.HasValue || !InitialToken1Amount.HasValue)
            return null;

        return Math.Round(InitialToken0Amount.Value * Token0PriceUsd + InitialToken1Amount.Value * Token1PriceUsd, 2);
    }

    public decimal? CalculateImpermanentLoss()
    {
        var hodl = CalculateHodlValue();
        if (!hodl.HasValue)
            return null;

        return Math.Round(PositionValue - hodl.Value, 2);
    }

    public decimal? CalculateImpermanentLossPercentage()
    {
        var hodl = CalculateHodlValue();
        if (!hodl.HasValue || hodl.Value == 0)
            return null;

        return Math.Round((PositionValue / hodl.Value - 1m) * 100m, 2);
    }

    public decimal? CalculateEstimatedFeeApr(DateOnly? asOfDate = null)
    {
        if (!OpenedDate.HasValue || !InitialDepositValue.HasValue || InitialDepositValue.Value <= 0)
            return null;

        var today = asOfDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var daysOpen = today.DayNumber - OpenedDate.Value.DayNumber;
        if (daysOpen <= 0)
            return null;

        var totalFees = UncollectedFeesValue + RealizedFeesValue;
        return Math.Round(totalFees / InitialDepositValue.Value * (365m / daysOpen) * 100m, 2);
    }

    public LiquidityPoolDetails WithUpdatedPoolState(
        string token0Symbol,
        string token1Symbol,
        string token0Address,
        string token1Address,
        int token0Decimals,
        int token1Decimals,
        int feeTierBps,
        int tickLower,
        int tickUpper,
        int currentTick,
        decimal priceLower,
        decimal priceUpper,
        decimal currentPrice,
        bool invertPriceDisplay,
        string liquidityRaw,
        decimal token0Amount,
        decimal token1Amount,
        decimal uncollectedFees0,
        decimal uncollectedFees1,
        decimal token0PriceUsd,
        decimal token1PriceUsd)
    {
        return new LiquidityPoolDetails(
            Protocol,
            Network,
            PositionTokenId,
            CurrencyCode,
            IncludeUncollectedFeesInValue,
            CustomRpcUrl,
            InitialDepositValue,
            InitialToken0Amount,
            InitialToken1Amount,
            OpenedDate,
            RealizedFeesValue,
            token0Symbol,
            token1Symbol,
            token0Address,
            token1Address,
            token0Decimals,
            token1Decimals,
            feeTierBps,
            tickLower,
            tickUpper,
            currentTick,
            priceLower,
            priceUpper,
            currentPrice,
            invertPriceDisplay,
            liquidityRaw,
            token0Amount,
            token1Amount,
            uncollectedFees0,
            uncollectedFees1,
            token0PriceUsd,
            token1PriceUsd);
    }

    public IAssetDetails WithUpdatedPrice(decimal newPrice)
    {
        return new LiquidityPoolDetails(
            Protocol,
            Network,
            PositionTokenId,
            CurrencyCode,
            IncludeUncollectedFeesInValue,
            CustomRpcUrl,
            InitialDepositValue,
            InitialToken0Amount,
            InitialToken1Amount,
            OpenedDate,
            RealizedFeesValue,
            Token0Symbol,
            Token1Symbol,
            Token0Address,
            Token1Address,
            Token0Decimals,
            Token1Decimals,
            FeeTierBps,
            TickLower,
            TickUpper,
            CurrentTick,
            PriceLower,
            PriceUpper,
            newPrice,
            InvertPriceDisplay,
            LiquidityRaw,
            Token0Amount,
            Token1Amount,
            UncollectedFees0,
            UncollectedFees1,
            Token0PriceUsd,
            Token1PriceUsd);
    }
}
