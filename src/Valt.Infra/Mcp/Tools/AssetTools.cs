using System.ComponentModel;
using System.Globalization;
using ModelContextProtocol.Server;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Queries;
using Valt.App.Modules.Assets.Commands.AddLoanStateUpdate;
using Valt.App.Modules.Assets.Commands.CreateBasicAsset;
using Valt.App.Modules.Assets.Commands.CreateBtcLending;
using Valt.App.Modules.Assets.Commands.CreateBtcLoan;
using Valt.App.Modules.Assets.Commands.CreateLeveragedPosition;
using Valt.App.Modules.Assets.Commands.CreateLiquidityPool;
using Valt.App.Modules.Assets.Commands.CreateRealEstateAsset;
using Valt.App.Modules.Assets.Commands.CreateAssetGroup;
using Valt.App.Modules.Assets.Commands.DeleteAsset;
using Valt.App.Modules.Assets.Commands.DeleteAssetGroup;
using Valt.App.Modules.Assets.Commands.DeleteLoanStateUpdate;
using Valt.App.Modules.Assets.Commands.EditAsset;
using Valt.App.Modules.Assets.Commands.EditAssetGroup;
using Valt.App.Modules.Assets.Commands.MarkAssetAsSold;
using Valt.App.Modules.Assets.Commands.MoveAssetToGroup;
using Valt.App.Modules.Assets.Commands.RefreshLiquidityPool;
using Valt.App.Modules.Assets.Commands.RepayLoan;
using Valt.App.Modules.Assets.Commands.SetAssetIncludeInNetWorth;
using Valt.App.Modules.Assets.Commands.SetAssetVisibility;
using Valt.App.Modules.Assets.Commands.UndoAssetSale;
using Valt.App.Modules.Assets.Commands.UpdateAssetPrice;
using Valt.App.Modules.Assets.Commands.UpdateAssetQuantity;
using Valt.App.Modules.Assets.DTOs;
using Valt.App.Modules.Assets.Queries.GetAsset;
using Valt.App.Modules.Assets.Queries.GetAssetGroups;
using Valt.App.Modules.Assets.Queries.GetAssets;
using Valt.App.Modules.Assets.Queries.GetAssetSummary;
using Valt.App.Modules.Assets.Queries.GetBtcLoansDashboard;
using Valt.App.Modules.Assets.Queries.GetLatestLoanState;
using Valt.App.Modules.Assets.Queries.GetLoanStateTimeline;
using Valt.App.Modules.Assets.Queries.GetSoldAssets;
using Valt.App.Modules.Assets.Queries.GetVisibleAssets;
using Valt.App.Modules.Assets.Queries.PreviewLiquidityPool;
using Valt.App.Modules.Budget.Accounts.Queries.GetAccountSummaries;
using Valt.Core.Common;
using Valt.Core.Modules.Assets;
using Valt.App.Kernel.Notifications;
using Valt.Infra.Crawlers.HistoricPriceCrawlers;
using Valt.Infra.Crawlers.LivePriceCrawlers.Bitcoin.Providers;
using Valt.Infra.Crawlers.LivePriceCrawlers.Fiat.Providers;
using Valt.Infra.Mcp.Notifications;
using Valt.Infra.Modules.Assets.PriceProviders;
using Valt.Infra.Settings;

namespace Valt.Infra.Mcp.Tools;

/// <summary>
/// MCP tools for asset management.
/// Assets are external investments tracked separately from accounts (stocks, ETFs, crypto, real estate, etc.).
/// </summary>
[McpServerToolType]
public class AssetTools
{
    /// <summary>
    /// Gets all assets.
    /// </summary>
    [McpServerTool, Description("Get all tracked assets (investments like stocks, ETFs, crypto, real estate, etc.)")]
    public static async Task<IReadOnlyList<AssetDTO>> GetAssets(
        IQueryDispatcher queryDispatcher)
    {
        return await queryDispatcher.DispatchAsync(new GetAssetsQuery());
    }

    /// <summary>
    /// Gets visible assets only.
    /// </summary>
    [McpServerTool, Description("Get only visible assets")]
    public static async Task<IReadOnlyList<AssetDTO>> GetVisibleAssets(
        IQueryDispatcher queryDispatcher)
    {
        return await queryDispatcher.DispatchAsync(new GetVisibleAssetsQuery());
    }

    /// <summary>
    /// Gets a single asset by ID.
    /// </summary>
    [McpServerTool, Description("Get a single asset by its ID")]
    public static async Task<AssetDTO?> GetAsset(
        IQueryDispatcher queryDispatcher,
        [Description("The asset ID")] string assetId)
    {
        return await queryDispatcher.DispatchAsync(new GetAssetQuery { AssetId = assetId });
    }

    /// <summary>
    /// Gets the asset summary (totals for net worth calculation).
    /// </summary>
    [McpServerTool, Description("Get asset summary with totals in main currency and sats, including assets vs liabilities breakdown")]
    public static async Task<AssetSummaryDTO> GetAssetsSummary(
        IQueryDispatcher queryDispatcher,
        CurrencySettings currencySettings)
    {
        return await queryDispatcher.DispatchAsync(new GetAssetSummaryQuery
        {
            MainCurrencyCode = currencySettings.MainFiatCurrency
        });
    }

    /// <summary>
    /// Creates a basic asset (stock, ETF, crypto, commodity, or custom).
    /// </summary>
    [McpServerTool, Description("Create a basic asset (stock, ETF, crypto, commodity, or custom)")]
    public static async Task<string> CreateBasicAsset(
        ICommandDispatcher commandDispatcher,
        INotificationPublisher publisher,
        [Description("Asset name")] string name,
        [Description("Asset type: 0=Stock, 1=Etf, 2=Crypto, 3=Commodity, 6=Custom")] int assetType,
        [Description("Currency code (e.g., USD, BRL)")] string currencyCode,
        [Description("Ticker symbol (e.g., AAPL, BTC)")] string symbol,
        [Description("Quantity held")] decimal quantity,
        [Description("Current price per unit")] decimal currentPrice,
        [Description("Price source: 0=Manual, 1=YahooFinance, 2=LivePrice (for BTC only)")] int priceSource = 0,
        [Description("Include in net worth calculation")] bool includeInNetWorth = true,
        [Description("Visible in list")] bool visible = true,
        [Description("Icon identifier (optional)")] string? icon = null)
    {
        var result = await commandDispatcher.DispatchAsync(new CreateBasicAssetCommand
        {
            Name = name,
            AssetType = assetType,
            CurrencyCode = currencyCode,
            Symbol = symbol,
            Quantity = quantity,
            CurrentPrice = currentPrice,
            PriceSource = priceSource,
            IncludeInNetWorth = includeInNetWorth,
            Visible = visible,
            Icon = icon
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error!.Message}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Basic asset created with ID: {result.Value}";
    }

    /// <summary>
    /// Creates a real estate asset.
    /// </summary>
    [McpServerTool, Description("Create a real estate asset")]
    public static async Task<string> CreateRealEstateAsset(
        ICommandDispatcher commandDispatcher,
        INotificationPublisher publisher,
        [Description("Property name")] string name,
        [Description("Currency code (e.g., USD, BRL)")] string currencyCode,
        [Description("Current market value")] decimal currentValue,
        [Description("Property address (optional)")] string? address = null,
        [Description("Monthly rental income (optional)")] decimal? monthlyRentalIncome = null,
        [Description("Include in net worth calculation")] bool includeInNetWorth = true,
        [Description("Visible in list")] bool visible = true,
        [Description("Icon identifier (optional)")] string? icon = null)
    {
        var result = await commandDispatcher.DispatchAsync(new CreateRealEstateAssetCommand
        {
            Name = name,
            CurrencyCode = currencyCode,
            CurrentValue = currentValue,
            Address = address,
            MonthlyRentalIncome = monthlyRentalIncome,
            IncludeInNetWorth = includeInNetWorth,
            Visible = visible,
            Icon = icon
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error!.Message}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Real estate asset created with ID: {result.Value}";
    }

    /// <summary>
    /// Creates a leveraged position asset.
    /// </summary>
    [McpServerTool, Description("Create a leveraged trading position (futures, perpetuals, margin)")]
    public static async Task<string> CreateLeveragedPosition(
        ICommandDispatcher commandDispatcher,
        INotificationPublisher publisher,
        [Description("Position name")] string name,
        [Description("Currency code for collateral and P&L (e.g., USD)")] string currencyCode,
        [Description("Ticker symbol (e.g., BTC-PERP)")] string symbol,
        [Description("Collateral amount")] decimal collateral,
        [Description("Entry price")] decimal entryPrice,
        [Description("Current price")] decimal currentPrice,
        [Description("Leverage multiplier (e.g., 2, 5, 10)")] decimal leverage,
        [Description("Liquidation price")] decimal liquidationPrice,
        [Description("True for long position, false for short")] bool isLong = true,
        [Description("Price source: 0=Manual, 1=YahooFinance, 2=LivePrice (for BTC only)")] int priceSource = 0,
        [Description("Include in net worth calculation")] bool includeInNetWorth = true,
        [Description("Visible in list")] bool visible = true,
        [Description("Icon identifier (optional)")] string? icon = null,
        [Description("Input mode: 0=Collateral (default), 1=ExactPosition (specify positionSize instead)")] int inputMode = 0,
        [Description("Position size in underlying units (e.g., 0.2 BTC). Only used when inputMode=1")] decimal? positionSize = null,
        [Description("Collateral asset type: 0=Fiat (default), 1=Btc")] int collateralAssetType = 0,
        [Description("Number of contracts. Only used when collateralAssetType=1")] decimal contractCount = 0,
        [Description("Contract size in USD. Only used when collateralAssetType=1")] decimal contractSizeUsd = 0)
    {
        var result = await commandDispatcher.DispatchAsync(new CreateLeveragedPositionCommand
        {
            Name = name,
            CurrencyCode = currencyCode,
            Symbol = symbol,
            Collateral = collateral,
            EntryPrice = entryPrice,
            CurrentPrice = currentPrice,
            Leverage = leverage,
            LiquidationPrice = liquidationPrice,
            IsLong = isLong,
            PriceSource = priceSource,
            IncludeInNetWorth = includeInNetWorth,
            Visible = visible,
            Icon = icon,
            InputMode = inputMode,
            PositionSize = positionSize,
            CollateralAssetType = collateralAssetType,
            ContractCount = contractCount,
            ContractSizeUsd = contractSizeUsd
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error!.Message}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Leveraged position created with ID: {result.Value}";
    }

    /// <summary>
    /// Updates the current price of an asset.
    /// </summary>
    [McpServerTool, Description("Update the current price of an asset")]
    public static async Task<string> UpdateAssetPrice(
        ICommandDispatcher commandDispatcher,
        INotificationPublisher publisher,
        [Description("The asset ID")] string assetId,
        [Description("New current price")] decimal newPrice)
    {
        var result = await commandDispatcher.DispatchAsync(new UpdateAssetPriceCommand
        {
            AssetId = assetId,
            NewPrice = newPrice
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error!.Message}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Asset {assetId} price updated to {newPrice}";
    }

    /// <summary>
    /// Updates the quantity of a basic asset.
    /// </summary>
    [McpServerTool, Description("Update the quantity of a basic asset")]
    public static async Task<string> UpdateAssetQuantity(
        ICommandDispatcher commandDispatcher,
        INotificationPublisher publisher,
        [Description("The asset ID")] string assetId,
        [Description("New quantity")] decimal newQuantity)
    {
        var result = await commandDispatcher.DispatchAsync(new UpdateAssetQuantityCommand
        {
            AssetId = assetId,
            NewQuantity = newQuantity
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error!.Message}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Asset {assetId} quantity updated to {newQuantity}";
    }

    /// <summary>
    /// Toggles the visibility of an asset.
    /// </summary>
    [McpServerTool, Description("Toggle the visibility of an asset")]
    public static async Task<string> ToggleAssetVisibility(
        IQueryDispatcher queryDispatcher,
        ICommandDispatcher commandDispatcher,
        INotificationPublisher publisher,
        [Description("The asset ID")] string assetId)
    {
        var asset = await queryDispatcher.DispatchAsync(new GetAssetQuery { AssetId = assetId });
        if (asset is null)
        {
            return $"Error: Asset with ID {assetId} not found";
        }

        var result = await commandDispatcher.DispatchAsync(new SetAssetVisibilityCommand
        {
            AssetId = assetId,
            Visible = !asset.Visible
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error!.Message}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Asset {assetId} visibility set to {!asset.Visible}";
    }

    /// <summary>
    /// Toggles whether an asset is included in net worth.
    /// </summary>
    [McpServerTool, Description("Toggle whether an asset is included in net worth calculation")]
    public static async Task<string> ToggleAssetNetWorthInclusion(
        IQueryDispatcher queryDispatcher,
        ICommandDispatcher commandDispatcher,
        INotificationPublisher publisher,
        [Description("The asset ID")] string assetId)
    {
        var asset = await queryDispatcher.DispatchAsync(new GetAssetQuery { AssetId = assetId });
        if (asset is null)
        {
            return $"Error: Asset with ID {assetId} not found";
        }

        var result = await commandDispatcher.DispatchAsync(new SetAssetIncludeInNetWorthCommand
        {
            AssetId = assetId,
            IncludeInNetWorth = !asset.IncludeInNetWorth
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error!.Message}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Asset {assetId} include in net worth set to {!asset.IncludeInNetWorth}";
    }

    /// <summary>
    /// Creates a BTC-collateralized loan asset.
    /// </summary>
    [McpServerTool, Description("Create a BTC-collateralized loan (borrowing fiat against BTC collateral). Tracks LTV, health status, and accrued interest. Supports either daily APR accrual or a predefined fixed total debt (HodlHodl-style).")]
    public static async Task<string> CreateBtcLoan(
        ICommandDispatcher commandDispatcher,
        INotificationPublisher publisher,
        IAssetPriceProviderSelector priceProviderSelector,
        [Description("Loan name")] string name,
        [Description("Currency code for the loan (e.g., USD, BRL)")] string currencyCode,
        [Description("Lending platform name (e.g., HodlHodl, Ledn)")] string platformName,
        [Description("BTC collateral in satoshis")] long collateralSats,
        [Description("Borrowed fiat amount")] decimal loanAmount,
        [Description("Annual percentage rate as decimal (e.g., 0.12 for 12%). Ignored when fixedTotalDebt is set.")] decimal apr,
        [Description("Initial LTV ratio at loan origination (percentage, e.g., 50)")] decimal initialLtv,
        [Description("LTV ratio that triggers liquidation (percentage, e.g., 80)")] decimal liquidationLtv,
        [Description("LTV ratio that triggers margin call (percentage, e.g., 70)")] decimal marginCallLtv,
        [Description("Loan start date (yyyy-MM-dd)")] string loanStartDate,
        [Description("Fees paid for the loan")] decimal fees = 0,
        [Description("Repayment date (yyyy-MM-dd). Required when fixedTotalDebt is set.")] string? repaymentDate = null,
        [Description("Include in net worth calculation")] bool includeInNetWorth = true,
        [Description("Visible in list")] bool visible = true,
        [Description("Icon identifier (optional)")] string? icon = null,
        [Description("Optional predefined total debt for loans with a fixed repayment amount (e.g., HodlHodl). Must be >= loanAmount + fees. When set, APR is derived from the loan period; the 'apr' parameter is ignored and repaymentDate is required.")] decimal? fixedTotalDebt = null)
    {
        // Fetch current BTC price for LTV calculations
        decimal currentBtcPrice = 0;
        var priceResult = await priceProviderSelector.GetPriceAsync(AssetPriceSource.LivePrice, "BTC", currencyCode);
        if (priceResult is not null)
            currentBtcPrice = priceResult.Price;

        var result = await commandDispatcher.DispatchAsync(new CreateBtcLoanCommand
        {
            Name = name,
            CurrencyCode = currencyCode,
            PlatformName = platformName,
            CollateralSats = collateralSats,
            LoanAmount = loanAmount,
            Apr = apr,
            FixedTotalDebt = fixedTotalDebt,
            InitialLtv = initialLtv,
            LiquidationLtv = liquidationLtv,
            MarginCallLtv = marginCallLtv,
            Fees = fees,
            LoanStartDate = DateOnly.Parse(loanStartDate),
            RepaymentDate = string.IsNullOrWhiteSpace(repaymentDate) ? null : DateOnly.Parse(repaymentDate),
            CurrentBtcPrice = currentBtcPrice,
            IncludeInNetWorth = includeInNetWorth,
            Visible = visible,
            Icon = icon
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error!.Message}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"BTC loan created with ID: {result.Value}";
    }

    /// <summary>
    /// Creates a BTC/fiat lending position asset.
    /// </summary>
    [McpServerTool, Description("Create a lending position (lending fiat/BTC to a borrower or platform). Tracks earned interest.")]
    public static async Task<string> CreateBtcLending(
        ICommandDispatcher commandDispatcher,
        INotificationPublisher publisher,
        [Description("Lending position name")] string name,
        [Description("Currency code (e.g., USD, BRL)")] string currencyCode,
        [Description("Amount lent")] decimal amountLent,
        [Description("Annual percentage rate earned as decimal (e.g., 0.05 for 5%)")] decimal apr,
        [Description("Borrower or platform name")] string borrowerOrPlatformName,
        [Description("Lending start date (yyyy-MM-dd)")] string lendingStartDate,
        [Description("Expected repayment date (yyyy-MM-dd, optional)")] string? expectedRepaymentDate = null,
        [Description("Include in net worth calculation")] bool includeInNetWorth = true,
        [Description("Visible in list")] bool visible = true,
        [Description("Icon identifier (optional)")] string? icon = null)
    {
        var result = await commandDispatcher.DispatchAsync(new CreateBtcLendingCommand
        {
            Name = name,
            CurrencyCode = currencyCode,
            AmountLent = amountLent,
            Apr = apr,
            BorrowerOrPlatformName = borrowerOrPlatformName,
            LendingStartDate = DateOnly.Parse(lendingStartDate),
            ExpectedRepaymentDate = string.IsNullOrWhiteSpace(expectedRepaymentDate) ? null : DateOnly.Parse(expectedRepaymentDate),
            IncludeInNetWorth = includeInNetWorth,
            Visible = visible,
            Icon = icon
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error!.Message}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Lending position created with ID: {result.Value}";
    }

    /// <summary>
    /// Marks a BTC loan or lending position as repaid.
    /// </summary>
    [McpServerTool, Description("Mark a BTC loan or lending position as repaid")]
    public static async Task<string> RepayLoan(
        ICommandDispatcher commandDispatcher,
        INotificationPublisher publisher,
        [Description("The asset ID to mark as repaid")] string assetId)
    {
        var result = await commandDispatcher.DispatchAsync(new RepayLoanCommand
        {
            AssetId = assetId
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error!.Message}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Asset {assetId} marked as repaid";
    }

    /// <summary>
    /// Deletes an asset.
    /// </summary>
    [McpServerTool, Description("Delete an asset")]
    public static async Task<string> DeleteAsset(
        ICommandDispatcher commandDispatcher,
        INotificationPublisher publisher,
        [Description("The asset ID to delete")] string assetId)
    {
        var result = await commandDispatcher.DispatchAsync(new DeleteAssetCommand
        {
            AssetId = assetId
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error!.Message}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Asset {assetId} deleted successfully";
    }

    /// <summary>
    /// Gets all asset groups.
    /// </summary>
    [McpServerTool, Description("Get all asset groups")]
    public static async Task<IReadOnlyList<AssetGroupDTO>> GetAssetGroups(
        IQueryDispatcher queryDispatcher)
    {
        return await queryDispatcher.DispatchAsync(new GetAssetGroupsQuery());
    }

    /// <summary>
    /// Creates an asset group.
    /// </summary>
    [McpServerTool, Description("Create an asset group")]
    public static async Task<string> CreateAssetGroup(
        ICommandDispatcher commandDispatcher,
        INotificationPublisher publisher,
        [Description("Group name")] string name,
        [Description("Group description")] string description = "")
    {
        var result = await commandDispatcher.DispatchAsync(new CreateAssetGroupCommand
        {
            Name = name,
            Description = description
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error!.Message}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Asset group created with ID: {result.Value}";
    }

    /// <summary>
    /// Updates an asset group.
    /// </summary>
    [McpServerTool, Description("Update an asset group name and description")]
    public static async Task<string> UpdateAssetGroup(
        ICommandDispatcher commandDispatcher,
        INotificationPublisher publisher,
        [Description("The asset group ID")] string groupId,
        [Description("New group name")] string name,
        [Description("New group description")] string description = "")
    {
        var result = await commandDispatcher.DispatchAsync(new EditAssetGroupCommand
        {
            GroupId = groupId,
            Name = name,
            Description = description
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error!.Message}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Asset group {groupId} updated";
    }

    /// <summary>
    /// Deletes an asset group. Assets in the group become ungrouped.
    /// </summary>
    [McpServerTool, Description("Delete an asset group. Assets in the group will become ungrouped.")]
    public static async Task<string> DeleteAssetGroup(
        ICommandDispatcher commandDispatcher,
        INotificationPublisher publisher,
        [Description("The asset group ID to delete")] string groupId)
    {
        var result = await commandDispatcher.DispatchAsync(new DeleteAssetGroupCommand
        {
            GroupId = groupId
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error!.Message}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Asset group {groupId} deleted";
    }

    /// <summary>
    /// Moves an asset to a group.
    /// </summary>
    [McpServerTool, Description("Move an asset to an asset group")]
    public static async Task<string> MoveAssetToGroup(
        ICommandDispatcher commandDispatcher,
        INotificationPublisher publisher,
        [Description("The asset ID")] string assetId,
        [Description("The target group ID")] string groupId)
    {
        var result = await commandDispatcher.DispatchAsync(new MoveAssetToGroupCommand
        {
            AssetId = assetId,
            TargetGroupId = groupId
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error!.Message}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Asset {assetId} moved to group {groupId}";
    }

    /// <summary>
    /// Removes an asset from its group.
    /// </summary>
    [McpServerTool, Description("Remove an asset from its group")]
    public static async Task<string> RemoveAssetFromGroup(
        ICommandDispatcher commandDispatcher,
        INotificationPublisher publisher,
        [Description("The asset ID")] string assetId)
    {
        var result = await commandDispatcher.DispatchAsync(new MoveAssetToGroupCommand
        {
            AssetId = assetId,
            TargetGroupId = null
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error!.Message}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Asset {assetId} removed from group";
    }

    /// <summary>
    /// Adds a new state snapshot to a BTC-backed loan.
    /// </summary>
    [McpServerTool, Description("Add a new state snapshot to a BTC-backed loan")]
    public static async Task<string> AddLoanStateUpdate(
        ICommandDispatcher commandDispatcher,
        INotificationPublisher publisher,
        [Description("The asset ID")] string assetId,
        [Description("Effective date (yyyy-MM-dd)")] string effectiveDate,
        [Description("Borrowed principal still owed at the snapshot date")] decimal totalBorrowed,
        [Description("Interest accrued up to the snapshot date")] decimal interestAccruedUntilDate,
        [Description("BTC collateral in satoshis")] long collateralSats,
        [Description("APR as decimal (e.g., 0.12 for 12%)")] decimal apr,
        [Description("Fees paid")] decimal fees,
        [Description("Optional note")] string? note = null)
    {
        DateOnly parsedEffectiveDate;
        try
        {
            parsedEffectiveDate = DateOnly.ParseExact(effectiveDate, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
        catch (FormatException)
        {
            return "Error: Effective date must be in yyyy-MM-dd format";
        }

        var result = await commandDispatcher.DispatchAsync(new AddLoanStateUpdateCommand
        {
            AssetId = assetId,
            EffectiveDate = parsedEffectiveDate,
            TotalBorrowed = totalBorrowed,
            InterestAccruedUntilDate = interestAccruedUntilDate,
            CollateralSats = collateralSats,
            Apr = apr,
            Fees = fees,
            Note = note
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error!.Message}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Loan state snapshot added for asset {assetId}";
    }

    /// <summary>
    /// Deletes a state snapshot from a BTC-backed loan by its effective date.
    /// </summary>
    [McpServerTool, Description("Delete a state snapshot from a BTC-backed loan by its effective date")]
    public static async Task<string> DeleteLoanStateUpdate(
        ICommandDispatcher commandDispatcher,
        INotificationPublisher publisher,
        [Description("The asset ID")] string assetId,
        [Description("Effective date (yyyy-MM-dd)")] string effectiveDate)
    {
        DateOnly parsedEffectiveDate;
        try
        {
            parsedEffectiveDate = DateOnly.ParseExact(effectiveDate, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
        catch (FormatException)
        {
            return "Error: Effective date must be in yyyy-MM-dd format";
        }

        var result = await commandDispatcher.DispatchAsync(new DeleteLoanStateUpdateCommand
        {
            AssetId = assetId,
            EffectiveDate = parsedEffectiveDate
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error!.Message}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Loan state snapshot deleted for asset {assetId}";
    }

    /// <summary>
    /// Gets the full chronological snapshot timeline of a BTC-backed loan.
    /// </summary>
    [McpServerTool, Description("Get the full chronological snapshot timeline of a BTC-backed loan")]
    public static async Task<IReadOnlyList<LoanStateSnapshotDTO>> GetLoanStateTimeline(
        IQueryDispatcher queryDispatcher,
        [Description("The asset ID")] string assetId)
    {
        return await queryDispatcher.DispatchAsync(new GetLoanStateTimelineQuery { AssetId = assetId });
    }

    /// <summary>
    /// Gets the latest recorded state of a BTC-backed loan.
    /// </summary>
    [McpServerTool, Description("Get the latest recorded state of a BTC-backed loan")]
    public static async Task<LoanStateDTO?> GetLatestLoanState(
        IQueryDispatcher queryDispatcher,
        [Description("The asset ID")] string assetId)
    {
        return await queryDispatcher.DispatchAsync(new GetLatestLoanStateQuery { AssetId = assetId });
    }

    /// <summary>
    /// Marks an asset as sold on the given date.
    /// </summary>
    [McpServerTool, Description("Marks an asset as sold on the given date (defaults to today).")]
    public static async Task<string> MarkAssetAsSold(
        ICommandDispatcher commandDispatcher,
        INotificationPublisher notificationPublisher,
        [Description("The ID of the asset to mark as sold")] string assetId,
        [Description("Sale date in yyyy-MM-dd format (optional, defaults to today)")] string dateSold = "")
    {
        DateOnly? parsedDateSold = null;
        if (!string.IsNullOrWhiteSpace(dateSold))
        {
            if (!DateOnly.TryParseExact(dateSold, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
            {
                return "Error: dateSold must be in yyyy-MM-dd format.";
            }

            parsedDateSold = parsedDate;
        }

        var result = await commandDispatcher.DispatchAsync(new MarkAssetAsSoldCommand
        {
            AssetId = assetId,
            DateSold = parsedDateSold
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error!.Message}";
        }

        await notificationPublisher.PublishAsync(new McpDataChangedNotification());
        return "Asset marked as sold successfully.";
    }

    /// <summary>
    /// Reverts a previous asset sale and restores the asset to the active list.
    /// </summary>
    [McpServerTool, Description("Reverts a previous asset sale and restores the asset to the active list.")]
    public static async Task<string> UndoAssetSale(
        ICommandDispatcher commandDispatcher,
        INotificationPublisher notificationPublisher,
        [Description("The ID of the sold asset to restore")] string assetId)
    {
        var result = await commandDispatcher.DispatchAsync(new UndoAssetSaleCommand
        {
            AssetId = assetId
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error!.Message}";
        }

        await notificationPublisher.PublishAsync(new McpDataChangedNotification());
        return "Asset sale undone successfully.";
    }

    /// <summary>
    /// Lists all assets that have been marked as sold.
    /// </summary>
    [McpServerTool, Description("Lists all assets that have been marked as sold.")]
    public static async Task<IReadOnlyList<AssetDTO>> ListSoldAssets(
        IQueryDispatcher queryDispatcher)
    {
        return await queryDispatcher.DispatchAsync(new GetSoldAssetsQuery());
    }

    /// <summary>
    /// Creates a concentrated liquidity pool asset by fetching live on-chain position state.
    /// </summary>
    [McpServerTool, Description("Create a concentrated liquidity pool asset (Uniswap V3 & SushiSwap V3 on Base/Ethereum/Arbitrum/Polygon/Optimism; Uniswap V4 & PancakeSwap V3 on Base/Ethereum/Arbitrum; Aerodrome Slipstream on Base; Velodrome Slipstream on Optimism; HyperSwap V3 on HyperEVM)")]
    public static async Task<string> CreateLiquidityPool(
        ICommandDispatcher commandDispatcher,
        INotificationPublisher publisher,
        [Description("Asset display name (e.g., 'cbBTC/USDC 0.05% (Base)')")] string name,
        [Description("Protocol: 0=UniswapV3, 1=UniswapV4, 2=PancakeSwapV3, 3=SushiSwapV3, 4=AerodromeSlipstream, 5=VelodromeSlipstream, 6=HyperSwapV3")] int protocol,
        [Description("Network: 0=Base, 1=Ethereum, 2=Arbitrum, 3=Polygon, 4=Optimism, 5=HyperEvm")] int network,
        [Description("Position NFT token ID (non-negative integer string)")] string positionTokenId,
        [Description("Currency code (default USD)")] string currencyCode = "USD",
        [Description("Include uncollected fees in Net Worth value (default true)")] bool includeUncollectedFeesInValue = true,
        [Description("Optional initial deposit value in USD for PnL and APR tracking")] decimal? initialDepositValue = null,
        [Description("Optional initial Token 0 amount for Impermanent Loss vs HODL tracking")] decimal? initialToken0Amount = null,
        [Description("Optional initial Token 1 amount for Impermanent Loss vs HODL tracking")] decimal? initialToken1Amount = null,
        [Description("Optional opened date in yyyy-MM-dd format for Fee APR calculation")] string? openedDate = null,
        [Description("Optional realized/claimed fees already harvested (USD)")] decimal realizedFeesValue = 0m,
        [Description("Optional custom EVM JSON-RPC URL override")] string? customRpcUrl = null,
        [Description("Include in net worth calculation")] bool includeInNetWorth = true,
        [Description("Visible in list")] bool visible = true)
    {
        DateOnly? parsedOpenedDate = null;
        if (!string.IsNullOrWhiteSpace(openedDate))
        {
            if (!DateOnly.TryParseExact(openedDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
                return "Error: openedDate must be in yyyy-MM-dd format.";
            parsedOpenedDate = d;
        }

        var result = await commandDispatcher.DispatchAsync(new CreateLiquidityPoolCommand
        {
            Name = name,
            Protocol = (LiquidityPoolProtocol)protocol,
            Network = (LiquidityPoolNetwork)network,
            PositionTokenId = positionTokenId,
            CurrencyCode = currencyCode,
            IncludeUncollectedFeesInValue = includeUncollectedFeesInValue,
            InitialDepositValue = initialDepositValue,
            InitialToken0Amount = initialToken0Amount,
            InitialToken1Amount = initialToken1Amount,
            OpenedDate = parsedOpenedDate,
            RealizedFeesValue = realizedFeesValue,
            CustomRpcUrl = customRpcUrl,
            IncludeInNetWorth = includeInNetWorth,
            Visible = visible
        });

        if (result.IsFailure)
            return $"Error: {result.Error!.Message}";

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Liquidity pool asset created successfully. ID: {result.Value}";
    }

    /// <summary>
    /// Refreshes a liquidity pool asset's on-chain balances, range status, and uncollected fees.
    /// </summary>
    [McpServerTool, Description("Refresh a liquidity pool asset's live on-chain balances, range status, and uncollected fees")]
    public static async Task<string> RefreshLiquidityPool(
        ICommandDispatcher commandDispatcher,
        INotificationPublisher publisher,
        [Description("The liquidity pool asset ID")] string assetId)
    {
        var result = await commandDispatcher.DispatchAsync(new RefreshLiquidityPoolCommand
        {
            AssetId = assetId
        });

        if (result.IsFailure)
            return $"Error: {result.Error!.Message}";

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Liquidity pool asset {assetId} refreshed successfully.";
    }

    /// <summary>
    /// Edits an existing asset with partial-update semantics across all asset types.
    /// </summary>
    [McpServerTool, Description("Edit an existing asset. Only provided parameters are updated; omitted parameters keep their current values.")]
    public static async Task<string> EditAsset(
        ICommandDispatcher commandDispatcher,
        IQueryDispatcher queryDispatcher,
        INotificationPublisher publisher,
        [Description("The asset ID to edit")] string assetId,
        [Description("Optional new asset name")] string? name = null,
        [Description("Optional currency code (e.g., USD, BRL)")] string? currencyCode = null,
        [Description("Optional icon identifier")] string? icon = null,
        [Description("Optional include in net worth flag")] bool? includeInNetWorth = null,
        [Description("Optional visibility flag")] bool? visible = null,
        [Description("Basic asset: quantity held")] decimal? quantity = null,
        [Description("Basic/Leveraged asset: ticker symbol")] string? symbol = null,
        [Description("Price source: 0=Manual, 1=YahooFinance (Basic); 0=Manual, 1=YahooFinance, 2=LivePrice (LeveragedPosition)")] int? priceSource = null,
        [Description("Basic/Leveraged/BtcLoan: current price per unit (or BTC price for BtcLoan)")] decimal? currentPrice = null,
        [Description("Basic/RealEstate: acquisition date (yyyy-MM-dd)")] string? acquisitionDate = null,
        [Description("Basic/RealEstate: acquisition price")] decimal? acquisitionPrice = null,
        [Description("RealEstate: property address")] string? address = null,
        [Description("RealEstate: current market value")] decimal? currentValue = null,
        [Description("RealEstate: monthly rental income")] decimal? monthlyRentalIncome = null,
        [Description("LeveragedPosition: collateral amount")] decimal? collateral = null,
        [Description("LeveragedPosition: entry price")] decimal? entryPrice = null,
        [Description("LeveragedPosition: leverage multiplier")] decimal? leverage = null,
        [Description("LeveragedPosition: liquidation price")] decimal? liquidationPrice = null,
        [Description("LeveragedPosition: true for long, false for short")] bool? isLong = null,
        [Description("LeveragedPosition: input mode (0=Collateral, 1=ExactPosition)")] int? inputMode = null,
        [Description("LeveragedPosition: exact position size")] decimal? positionSize = null,
        [Description("LeveragedPosition: collateral asset type (0=Fiat, 1=Btc)")] int? collateralAssetType = null,
        [Description("LeveragedPosition: contract count (for BTC collateral)")] decimal? contractCount = null,
        [Description("LeveragedPosition: contract size USD (for BTC collateral)")] decimal? contractSizeUsd = null,
        [Description("BtcLoan: platform name")] string? platformName = null,
        [Description("BtcLoan: collateral in satoshis")] long? collateralSats = null,
        [Description("BtcLoan: borrowed fiat amount")] decimal? loanAmount = null,
        [Description("BtcLoan/BtcLending: annual percentage rate")] decimal? apr = null,
        [Description("BtcLoan: initial LTV percentage")] decimal? initialLtv = null,
        [Description("BtcLoan: liquidation LTV percentage")] decimal? liquidationLtv = null,
        [Description("BtcLoan: margin call LTV percentage")] decimal? marginCallLtv = null,
        [Description("BtcLoan: fees paid")] decimal? fees = null,
        [Description("BtcLoan: loan start date (yyyy-MM-dd)")] string? loanStartDate = null,
        [Description("BtcLoan/BtcLending: repayment date (yyyy-MM-dd)")] string? repaymentDate = null,
        [Description("BtcLoan/BtcLending: status (0=Active, 1=Repaid)")] int? loanStatus = null,
        [Description("BtcLoan: fixed total debt")] decimal? fixedTotalDebt = null,
        [Description("BtcLending: amount lent")] decimal? amountLent = null,
        [Description("BtcLending: borrower or platform name")] string? borrowerOrPlatformName = null,
        [Description("BtcLending: lending start date (yyyy-MM-dd)")] string? lendingStartDate = null,
        [Description("LiquidityPool: protocol (0=UniswapV3..6=HyperSwapV3)")] int? poolProtocol = null,
        [Description("LiquidityPool: network (0=Base..5=HyperEvm)")] int? poolNetwork = null,
        [Description("LiquidityPool: position token ID")] string? positionTokenId = null,
        [Description("LiquidityPool: custom RPC URL")] string? customRpcUrl = null,
        [Description("LiquidityPool: include uncollected fees in value")] bool? includeUncollectedFeesInValue = null,
        [Description("LiquidityPool: initial deposit value")] decimal? initialDepositValue = null,
        [Description("LiquidityPool: initial token 0 amount")] decimal? initialToken0Amount = null,
        [Description("LiquidityPool: initial token 1 amount")] decimal? initialToken1Amount = null,
        [Description("LiquidityPool: opened date (yyyy-MM-dd)")] string? openedDate = null,
        [Description("LiquidityPool: realized fees value")] decimal? realizedFeesValue = null)
    {
        var existing = await queryDispatcher.DispatchAsync(new GetAssetQuery { AssetId = assetId });
        if (existing is null)
            return $"Error: Asset with ID '{assetId}' not found.";

        if (!TryParseOptionalDate(acquisitionDate, nameof(acquisitionDate), out var parsedAcquisitionDate, out var dateError) ||
            !TryParseOptionalDate(loanStartDate, nameof(loanStartDate), out var parsedLoanStartDate, out dateError) ||
            !TryParseOptionalDate(repaymentDate, nameof(repaymentDate), out var parsedRepaymentDate, out dateError) ||
            !TryParseOptionalDate(lendingStartDate, nameof(lendingStartDate), out var parsedLendingStartDate, out dateError) ||
            !TryParseOptionalDate(openedDate, nameof(openedDate), out var parsedOpenedDate, out dateError))
        {
            return dateError!;
        }

        var (details, detailsError) = BuildEditAssetDetails(
            existing,
            currencyCode,
            quantity,
            symbol,
            priceSource,
            currentPrice,
            parsedAcquisitionDate,
            acquisitionPrice,
            address,
            currentValue,
            monthlyRentalIncome,
            collateral,
            entryPrice,
            leverage,
            liquidationPrice,
            isLong,
            inputMode,
            positionSize,
            collateralAssetType,
            contractCount,
            contractSizeUsd,
            platformName,
            collateralSats,
            loanAmount,
            apr,
            initialLtv,
            liquidationLtv,
            marginCallLtv,
            fees,
            parsedLoanStartDate,
            parsedRepaymentDate,
            loanStatus,
            fixedTotalDebt,
            amountLent,
            borrowerOrPlatformName,
            parsedLendingStartDate,
            poolProtocol,
            poolNetwork,
            positionTokenId,
            customRpcUrl,
            includeUncollectedFeesInValue,
            initialDepositValue,
            initialToken0Amount,
            initialToken1Amount,
            parsedOpenedDate,
            realizedFeesValue);

        if (details is null)
            return detailsError ?? "Error: Invalid asset details.";

        var resolvedName = name ?? existing.Name;
        var result = await commandDispatcher.DispatchAsync(new EditAssetCommand
        {
            AssetId = assetId,
            Name = resolvedName,
            Details = details,
            Icon = icon ?? existing.Icon,
            IncludeInNetWorth = includeInNetWorth ?? existing.IncludeInNetWorth,
            Visible = visible ?? existing.Visible
        });

        if (result.IsFailure)
            return $"Error: {result.Error?.Message ?? "Unknown error"}";

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Asset '{resolvedName}' ({assetId}) updated successfully.";
    }

    /// <summary>
    /// Gets the BTC-backed loans dashboard with total debt, collateralization, LTV health, and stack coverage.
    /// </summary>
    [McpServerTool, Description("Get the BTC-backed loans dashboard with total debt, collateralization, LTV health, and stack coverage")]
    public static async Task<BtcLoansDashboardDTO> GetBtcLoansDashboard(
        IQueryDispatcher queryDispatcher,
        CurrencySettings currencySettings,
        IBitcoinPriceProvider bitcoinPriceProvider,
        IFiatPriceProviderSelector fiatPriceProviderSelector,
        ILocalHistoricalPriceProvider historicalPriceProvider,
        [Description("Optional main fiat currency code override (e.g., 'USD', 'BRL')")] string? currencyCode = null,
        [Description("Optional custom BTC price in USD for what-if simulation")] decimal? customBtcPriceUsd = null,
        [Description("Optional BTC stack override in satoshis")] long? totalBtcStackSats = null)
    {
        var mainCurrency = string.IsNullOrWhiteSpace(currencyCode)
            ? currencySettings.MainFiatCurrency
            : currencyCode.ToUpperInvariant();

        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));

        decimal? btcPriceUsd = null;
        try
        {
            var btcPrice = await bitcoinPriceProvider.GetAsync();
            btcPriceUsd = btcPrice.Items.FirstOrDefault(i => i.CurrencyCode == "USD")?.Price;
        }
        catch
        {
            btcPriceUsd = await historicalPriceProvider.GetUsdBitcoinRateAtAsync(yesterday);
        }

        IReadOnlyDictionary<string, decimal>? fiatRates;
        try
        {
            var allFiatCurrencies = FiatCurrency.GetAll().ToList();
            var fiatPrices = await fiatPriceProviderSelector.GetAsync(allFiatCurrencies);
            fiatRates = fiatPrices.Items.ToDictionary(item => item.Currency.Code, item => item.Price);
        }
        catch
        {
            var historicalRates = await historicalPriceProvider.GetAllFiatRatesAtAsync(yesterday);
            fiatRates = historicalRates.ToDictionary(rate => rate.Currency.Code, rate => rate.Rate);
        }

        var stackSats = totalBtcStackSats
            ?? (await queryDispatcher.DispatchAsync(new GetAccountSummariesQuery(false)))
                .Items
                .Where(x => x.IsBtcAccount)
                .Sum(x => x.SatsTotal ?? 0L);

        return await queryDispatcher.DispatchAsync(new GetBtcLoansDashboardQuery
        {
            MainCurrencyCode = mainCurrency,
            BtcPriceUsd = btcPriceUsd,
            CustomBtcPriceUsd = customBtcPriceUsd,
            FiatRates = fiatRates,
            TotalBtcStackSats = stackSats
        });
    }

    /// <summary>
    /// Previews an on-chain concentrated liquidity pool position without saving it.
    /// </summary>
    [McpServerTool, Description("Preview an on-chain concentrated liquidity pool position without saving it")]
    public static async Task<LiquidityPoolSnapshotDTO?> PreviewLiquidityPool(
        IQueryDispatcher queryDispatcher,
        [Description("Protocol: 0=UniswapV3, 1=UniswapV4, 2=PancakeSwapV3, 3=SushiSwapV3, 4=AerodromeSlipstream, 5=VelodromeSlipstream, 6=HyperSwapV3")] int protocol,
        [Description("Network: 0=Base, 1=Ethereum, 2=Arbitrum, 3=Polygon, 4=Optimism, 5=HyperEvm")] int network,
        [Description("On-chain NFT position token ID")] string positionTokenId,
        [Description("Optional custom RPC URL override")] string? customRpcUrl = null)
    {
        var poolProtocol = (LiquidityPoolProtocol)protocol;
        var poolNetwork = (LiquidityPoolNetwork)network;

        if (!Enum.IsDefined(poolProtocol) || !Enum.IsDefined(poolNetwork))
            return null;

        return await queryDispatcher.DispatchAsync(new PreviewLiquidityPoolQuery
        {
            Protocol = poolProtocol,
            Network = poolNetwork,
            PositionTokenId = positionTokenId,
            CustomRpcUrl = customRpcUrl
        });
    }

    private static bool TryParseOptionalDate(
        string? value,
        string paramName,
        out DateOnly? parsed,
        out string? error)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            parsed = null;
            error = null;
            return true;
        }

        if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            parsed = date;
            error = null;
            return true;
        }

        parsed = null;
        error = $"Error: {paramName} must be in yyyy-MM-dd format.";
        return false;
    }

    private static (AssetDetailsInputDTO? Details, string? Error) BuildEditAssetDetails(
        AssetDTO existing,
        string? currencyCode,
        decimal? quantity,
        string? symbol,
        int? priceSource,
        decimal? currentPrice,
        DateOnly? acquisitionDate,
        decimal? acquisitionPrice,
        string? address,
        decimal? currentValue,
        decimal? monthlyRentalIncome,
        decimal? collateral,
        decimal? entryPrice,
        decimal? leverage,
        decimal? liquidationPrice,
        bool? isLong,
        int? inputMode,
        decimal? positionSize,
        int? collateralAssetType,
        decimal? contractCount,
        decimal? contractSizeUsd,
        string? platformName,
        long? collateralSats,
        decimal? loanAmount,
        decimal? apr,
        decimal? initialLtv,
        decimal? liquidationLtv,
        decimal? marginCallLtv,
        decimal? fees,
        DateOnly? loanStartDate,
        DateOnly? repaymentDate,
        int? loanStatus,
        decimal? fixedTotalDebt,
        decimal? amountLent,
        string? borrowerOrPlatformName,
        DateOnly? lendingStartDate,
        int? poolProtocol,
        int? poolNetwork,
        string? positionTokenId,
        string? customRpcUrl,
        bool? includeUncollectedFeesInValue,
        decimal? initialDepositValue,
        decimal? initialToken0Amount,
        decimal? initialToken1Amount,
        DateOnly? openedDate,
        decimal? realizedFeesValue)
    {
        var resolvedCurrency = currencyCode ?? existing.CurrencyCode;

        switch ((AssetTypes)existing.AssetTypeId)
        {
            case AssetTypes.Stock:
            case AssetTypes.Etf:
            case AssetTypes.Crypto:
            case AssetTypes.Commodity:
            case AssetTypes.Custom:
            {
                var resolvedPriceSource = priceSource ?? existing.PriceSourceId ?? 0;
                if (resolvedPriceSource is not (0 or 1))
                    return (null, "Error: PriceSource for basic assets must be 0 (Manual) or 1 (YahooFinance).");

                return (new BasicAssetDetailsInputDTO
                {
                    CurrencyCode = resolvedCurrency,
                    AssetType = existing.AssetTypeId,
                    Quantity = quantity ?? existing.Quantity ?? 0m,
                    Symbol = symbol ?? existing.Symbol ?? string.Empty,
                    PriceSource = resolvedPriceSource,
                    CurrentPrice = currentPrice ?? existing.CurrentPrice,
                    AcquisitionDate = acquisitionDate ?? existing.AcquisitionDate,
                    AcquisitionPrice = acquisitionPrice ?? existing.AcquisitionPrice
                }, null);
            }

            case AssetTypes.RealEstate:
                return (new RealEstateAssetDetailsInputDTO
                {
                    CurrencyCode = resolvedCurrency,
                    Address = address ?? existing.Address,
                    CurrentValue = currentValue ?? existing.CurrentValue,
                    MonthlyRentalIncome = monthlyRentalIncome ?? existing.MonthlyRentalIncome,
                    AcquisitionDate = acquisitionDate ?? existing.AcquisitionDate,
                    AcquisitionPrice = acquisitionPrice ?? existing.AcquisitionPrice
                }, null);

            case AssetTypes.LeveragedPosition:
            {
                var resolvedPriceSource = priceSource ?? existing.PriceSourceId ?? 0;
                if (resolvedPriceSource is not (0 or 1 or 2))
                    return (null, "Error: PriceSource for leveraged positions must be 0 (Manual), 1 (YahooFinance), or 2 (LivePrice).");

                return (new LeveragedPositionDetailsInputDTO
                {
                    CurrencyCode = resolvedCurrency,
                    Symbol = symbol ?? existing.Symbol ?? string.Empty,
                    Collateral = collateral ?? existing.Collateral ?? 0m,
                    EntryPrice = entryPrice ?? existing.EntryPrice ?? 0m,
                    CurrentPrice = currentPrice ?? existing.CurrentPrice,
                    Leverage = leverage ?? existing.Leverage ?? 1m,
                    LiquidationPrice = liquidationPrice ?? existing.LiquidationPrice ?? 0m,
                    IsLong = isLong ?? existing.IsLong ?? true,
                    PriceSource = resolvedPriceSource,
                    InputMode = inputMode ?? existing.InputModeId ?? 0,
                    PositionSize = positionSize ?? existing.PositionSize,
                    CollateralAssetType = collateralAssetType ?? existing.CollateralAssetTypeId ?? 0,
                    ContractCount = contractCount ?? existing.ContractCount ?? 0m,
                    ContractSizeUsd = contractSizeUsd ?? existing.ContractSizeUsd ?? 0m
                }, null);
            }

            case AssetTypes.BtcLoan:
                return (new BtcLoanDetailsInputDTO
                {
                    CurrencyCode = resolvedCurrency,
                    PlatformName = platformName ?? existing.PlatformName ?? string.Empty,
                    CollateralSats = collateralSats ?? existing.CollateralSats ?? 0L,
                    LoanAmount = loanAmount ?? existing.LoanAmount ?? 0m,
                    Apr = apr ?? existing.Apr ?? 0m,
                    InitialLtv = initialLtv ?? existing.InitialLtv ?? 0m,
                    LiquidationLtv = liquidationLtv ?? existing.LiquidationLtv ?? 0m,
                    MarginCallLtv = marginCallLtv ?? existing.MarginCallLtv ?? 0m,
                    Fees = fees ?? existing.Fees ?? 0m,
                    LoanStartDate = loanStartDate ?? existing.LoanStartDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
                    RepaymentDate = repaymentDate ?? existing.RepaymentDate,
                    CurrentBtcPrice = currentPrice ?? existing.CurrentPrice,
                    Status = loanStatus ?? existing.LoanStatusId ?? 0,
                    FixedTotalDebt = fixedTotalDebt ?? existing.FixedTotalDebt
                }, null);

            case AssetTypes.BtcLending:
                return (new BtcLendingDetailsInputDTO
                {
                    CurrencyCode = resolvedCurrency,
                    AmountLent = amountLent ?? existing.AmountLent ?? 0m,
                    Apr = apr ?? existing.Apr ?? 0m,
                    BorrowerOrPlatformName = borrowerOrPlatformName ?? existing.BorrowerOrPlatformName ?? string.Empty,
                    LendingStartDate = lendingStartDate ?? existing.LendingStartDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
                    ExpectedRepaymentDate = repaymentDate ?? existing.RepaymentDate,
                    Status = loanStatus ?? existing.LoanStatusId ?? 0
                }, null);

            case AssetTypes.LiquidityPool:
                return (new LiquidityPoolDetailsInputDTO
                {
                    CurrencyCode = resolvedCurrency,
                    Protocol = poolProtocol ?? existing.PoolProtocolId ?? 0,
                    Network = poolNetwork ?? existing.PoolNetworkId ?? 0,
                    PositionTokenId = positionTokenId ?? existing.PositionTokenId ?? string.Empty,
                    CustomRpcUrl = customRpcUrl ?? existing.CustomRpcUrl,
                    IncludeUncollectedFeesInValue = includeUncollectedFeesInValue ?? existing.IncludeUncollectedFeesInValue ?? true,
                    InitialDepositValue = initialDepositValue ?? existing.InitialDepositValue,
                    InitialToken0Amount = initialToken0Amount ?? existing.InitialToken0Amount,
                    InitialToken1Amount = initialToken1Amount ?? existing.InitialToken1Amount,
                    OpenedDate = openedDate ?? existing.OpenedDate,
                    RealizedFeesValue = realizedFeesValue ?? existing.RealizedFeesValue ?? 0m,
                    Snapshot = null
                }, null);

            default:
                return (null, $"Error: Unsupported asset type '{existing.AssetTypeId}'.");
        }
    }
}
