namespace Valt.App.Modules.Assets.DTOs;

/// <summary>
/// DTO representing an Asset for display purposes.
/// </summary>
public record AssetDTO
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required int AssetTypeId { get; init; }
    public required string AssetTypeName { get; init; }
    public required string Icon { get; init; }
    public required bool IncludeInNetWorth { get; init; }
    public required bool Visible { get; init; }
    public required DateTime LastPriceUpdateAt { get; init; }
    public required DateTime CreatedAt { get; init; }
    public required int DisplayOrder { get; init; }
    public string? GroupId { get; init; }

    // Price and value information
    public required decimal CurrentPrice { get; init; }
    public required decimal CurrentValue { get; init; }
    public required string CurrencyCode { get; init; }

    // Basic asset specific (nullable for other types)
    public decimal? Quantity { get; init; }
    public string? Symbol { get; init; }
    public int? PriceSourceId { get; init; }

    // Real estate specific
    public string? Address { get; init; }
    public decimal? MonthlyRentalIncome { get; init; }

    // Leveraged position specific
    public decimal? Collateral { get; init; }
    public decimal? EntryPrice { get; init; }
    public decimal? Leverage { get; init; }
    public decimal? LiquidationPrice { get; init; }
    public bool? IsLong { get; init; }
    public decimal? DistanceToLiquidation { get; init; }
    public bool? IsAtRisk { get; init; }
    public decimal? PositionSize { get; init; }
    public decimal? CurrentBtcValue { get; init; }
    public int? InputModeId { get; init; }
    public int? CollateralAssetTypeId { get; init; }
    public decimal? ContractCount { get; init; }
    public decimal? ContractSizeUsd { get; init; }

    // BTC loan specific
    public string? PlatformName { get; init; }
    public long? CollateralSats { get; init; }
    public decimal? LoanAmount { get; init; }
    public decimal? Apr { get; init; }
    public decimal? CurrentLtv { get; init; }
    public decimal? InitialLtv { get; init; }
    public decimal? LiquidationLtv { get; init; }
    public decimal? MarginCallLtv { get; init; }
    public decimal? MarginCallPrice { get; init; }
    public decimal? Fees { get; init; }
    public DateOnly? LoanStartDate { get; init; }
    public DateOnly? RepaymentDate { get; init; }
    public int? LoanStatusId { get; init; }
    public string? LoanStatusName { get; init; }
    public int? LoanHealthStatusId { get; init; }
    public string? LoanHealthStatusName { get; init; }
    public decimal? AccruedInterest { get; init; }
    public decimal? TotalBorrowed { get; init; }
    public decimal? TotalDebt { get; init; }
    public decimal? DistanceToLiquidationLtv { get; init; }
    public int? DaysUntilRepayment { get; init; }
    public decimal? FixedTotalDebt { get; init; }
    public bool HasFixedTotalDebt { get; init; }
    public IReadOnlyList<LoanStateSnapshotDTO>? Snapshots { get; init; }

    // BTC lending specific
    public decimal? AmountLent { get; init; }
    public string? BorrowerOrPlatformName { get; init; }
    public DateOnly? LendingStartDate { get; init; }
    public decimal? EarnedInterest { get; init; }

    // Liquidity pool specific
    public int? PoolProtocolId { get; init; }
    public int? PoolNetworkId { get; init; }
    public string? PositionTokenId { get; init; }
    public string? CustomRpcUrl { get; init; }
    public string? Token0Symbol { get; init; }
    public string? Token1Symbol { get; init; }
    public string? Token0Address { get; init; }
    public string? Token1Address { get; init; }
    public int? Token0Decimals { get; init; }
    public int? Token1Decimals { get; init; }
    public int? FeeTierBps { get; init; }
    public int? TickLower { get; init; }
    public int? TickUpper { get; init; }
    public int? CurrentTick { get; init; }
    public decimal? PriceLower { get; init; }
    public decimal? PriceUpper { get; init; }
    public bool? InvertPriceDisplay { get; init; }
    public string? LiquidityRaw { get; init; }
    public decimal? Token0Amount { get; init; }
    public decimal? Token1Amount { get; init; }
    public decimal? UncollectedFees0 { get; init; }
    public decimal? UncollectedFees1 { get; init; }
    public decimal? Token0PriceUsd { get; init; }
    public decimal? Token1PriceUsd { get; init; }
    public decimal? PositionValue { get; init; }
    public decimal? UncollectedFeesValue { get; init; }
    public decimal? RealizedFeesValue { get; init; }
    public bool? IncludeUncollectedFeesInValue { get; init; }
    public int? RangeStatusId { get; init; }
    public decimal? RangePositionPercent { get; init; }
    public decimal? InitialDepositValue { get; init; }
    public decimal? InitialToken0Amount { get; init; }
    public decimal? InitialToken1Amount { get; init; }
    public DateOnly? OpenedDate { get; init; }
    public decimal? HodlValue { get; init; }
    public decimal? ImpermanentLoss { get; init; }
    public decimal? ImpermanentLossPercentage { get; init; }
    public decimal? EstimatedFeeApr { get; init; }

    // Common acquisition and P&L fields (for all asset types)
    public DateOnly? AcquisitionDate { get; init; }
    public decimal? AcquisitionPrice { get; init; }
    public decimal? PnL { get; init; }
    public decimal? PnLPercentage { get; init; }

    // Sold-state fields
    public bool IsSold { get; init; }
    public DateOnly? DateSold { get; init; }
    public bool PreviousVisibility { get; init; }
}
