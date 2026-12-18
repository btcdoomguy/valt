using Valt.App.Kernel;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Validation;
using Valt.App.Modules.Assets.Contracts;
using Valt.App.Modules.Assets.DTOs;
using Valt.Core.Common;
using Valt.Core.Common.Exceptions;
using Valt.Core.Modules.Assets;
using Valt.Core.Modules.Assets.Contracts;
using Valt.Core.Modules.Assets.Details;

namespace Valt.App.Modules.Assets.Commands.EditAsset;

internal sealed class EditAssetHandler : ICommandHandler<EditAssetCommand, Unit>
{
    private readonly IAssetRepository _assetRepository;
    private readonly IValidator<EditAssetCommand> _validator;
    private readonly ILiquidityPoolStateFetcher? _liquidityPoolStateFetcher;

    public EditAssetHandler(
        IAssetRepository assetRepository,
        IValidator<EditAssetCommand> validator,
        ILiquidityPoolStateFetcher? liquidityPoolStateFetcher = null)
    {
        _assetRepository = assetRepository;
        _validator = validator;
        _liquidityPoolStateFetcher = liquidityPoolStateFetcher;
    }

    public async Task<Result<Unit>> HandleAsync(
        EditAssetCommand command,
        CancellationToken ct = default)
    {
        var validation = _validator.Validate(command);
        if (!validation.IsValid)
            return Result<Unit>.Failure(
                new Error("VALIDATION_FAILED", "Validation failed", validation.Errors));

        var asset = await _assetRepository.GetByIdAsync(new AssetId(command.AssetId));
        if (asset is null)
            return Result<Unit>.NotFound("Asset", command.AssetId);

        // Validate currency
        try
        {
            FiatCurrency.GetFromCode(command.Details.CurrencyCode);
        }
        catch (InvalidCurrencyCodeException)
        {
            return Result<Unit>.Failure(
                "INVALID_CURRENCY",
                $"Invalid currency code: {command.Details.CurrencyCode}");
        }

        var detailsResult = await BuildDetailsAsync(command.Details, asset, ct);
        if (detailsResult.IsFailure)
            return Result<Unit>.Failure(detailsResult.Error!);

        var assetName = new AssetName(command.Name);
        var icon = string.IsNullOrWhiteSpace(command.Icon)
            ? asset.Icon
            : Icon.RestoreFromId(command.Icon);

        asset.Edit(assetName, detailsResult.Value!, icon, command.IncludeInNetWorth, command.Visible);
        await _assetRepository.SaveAsync(asset);

        return Result<Unit>.Success(Unit.Value);
    }

    private async Task<Result<IAssetDetails>> BuildDetailsAsync(AssetDetailsInputDTO dto, Asset existingAsset, CancellationToken ct)
    {
        return dto switch
        {
            BasicAssetDetailsInputDTO basic => Result<IAssetDetails>.Success(new BasicAssetDetails(
                assetType: (AssetTypes)basic.AssetType,
                quantity: basic.Quantity,
                symbol: basic.Symbol,
                priceSource: (AssetPriceSource)basic.PriceSource,
                currentPrice: basic.CurrentPrice,
                currencyCode: basic.CurrencyCode,
                acquisitionDate: basic.AcquisitionDate,
                acquisitionPrice: basic.AcquisitionPrice)),

            RealEstateAssetDetailsInputDTO realEstate => Result<IAssetDetails>.Success(new RealEstateAssetDetails(
                currentValue: realEstate.CurrentValue,
                currencyCode: realEstate.CurrencyCode,
                address: realEstate.Address,
                monthlyRentalIncome: realEstate.MonthlyRentalIncome,
                acquisitionDate: realEstate.AcquisitionDate,
                acquisitionPrice: realEstate.AcquisitionPrice)),

            LeveragedPositionDetailsInputDTO leveraged => BuildLeveragedDetails(leveraged),

            BtcLoanDetailsInputDTO btcLoan => BuildBtcLoanDetails(btcLoan, existingAsset),

            BtcLendingDetailsInputDTO btcLending => Result<IAssetDetails>.Success(new BtcLendingDetails(
                amountLent: btcLending.AmountLent,
                currencyCode: btcLending.CurrencyCode,
                apr: btcLending.Apr,
                expectedRepaymentDate: btcLending.ExpectedRepaymentDate,
                borrowerOrPlatformName: btcLending.BorrowerOrPlatformName,
                lendingStartDate: btcLending.LendingStartDate,
                status: (LoanStatus)btcLending.Status)),

            LiquidityPoolDetailsInputDTO lp => await BuildLiquidityPoolDetailsAsync(lp, existingAsset, ct),

            _ => Result<IAssetDetails>.Failure("UNKNOWN_DETAILS_TYPE", "Unknown asset details type")
        };
    }

    private async Task<Result<IAssetDetails>> BuildLiquidityPoolDetailsAsync(
        LiquidityPoolDetailsInputDTO input,
        Asset existingAsset,
        CancellationToken ct)
    {
        var protocol = (LiquidityPoolProtocol)input.Protocol;
        var network = (LiquidityPoolNetwork)input.Network;
        var tokenId = input.PositionTokenId.Trim();

        var existingLp = existingAsset.Details as LiquidityPoolDetails;
        var identityChanged = existingLp is null ||
                              existingLp.Protocol != protocol ||
                              existingLp.Network != network ||
                              !string.Equals(existingLp.PositionTokenId, tokenId, StringComparison.Ordinal);

        LiquidityPoolSnapshotDTO? snapshot = input.Snapshot;
        if (snapshot is null && identityChanged && _liquidityPoolStateFetcher is not null)
        {
            snapshot = await _liquidityPoolStateFetcher.FetchPositionStateAsync(network, protocol, tokenId, input.CustomRpcUrl, ct);
            if (snapshot is null)
            {
                return Result<IAssetDetails>.Failure(
                    "POOL_FETCH_FAILED",
                    $"Could not fetch {protocol} position #{tokenId} on {network}.");
            }
        }

        if (snapshot is not null)
        {
            return Result<IAssetDetails>.Success(new LiquidityPoolDetails(
                protocol: protocol,
                network: network,
                positionTokenId: tokenId,
                currencyCode: input.CurrencyCode,
                includeUncollectedFeesInValue: input.IncludeUncollectedFeesInValue,
                customRpcUrl: input.CustomRpcUrl,
                initialDepositValue: input.InitialDepositValue,
                initialToken0Amount: input.InitialToken0Amount,
                initialToken1Amount: input.InitialToken1Amount,
                openedDate: input.OpenedDate,
                realizedFeesValue: input.RealizedFeesValue,
                token0Symbol: snapshot.Token0Symbol,
                token1Symbol: snapshot.Token1Symbol,
                token0Address: snapshot.Token0Address,
                token1Address: snapshot.Token1Address,
                token0Decimals: snapshot.Token0Decimals,
                token1Decimals: snapshot.Token1Decimals,
                feeTierBps: snapshot.FeeTierBps,
                tickLower: snapshot.TickLower,
                tickUpper: snapshot.TickUpper,
                currentTick: snapshot.CurrentTick,
                priceLower: snapshot.PriceLower,
                priceUpper: snapshot.PriceUpper,
                currentPrice: snapshot.CurrentPrice,
                invertPriceDisplay: snapshot.InvertPriceDisplay,
                liquidityRaw: snapshot.LiquidityRaw,
                token0Amount: snapshot.Token0Amount,
                token1Amount: snapshot.Token1Amount,
                uncollectedFees0: snapshot.UncollectedFees0,
                uncollectedFees1: snapshot.UncollectedFees1,
                token0PriceUsd: snapshot.Token0PriceUsd,
                token1PriceUsd: snapshot.Token1PriceUsd));
        }

        if (existingLp is not null)
        {
            return Result<IAssetDetails>.Success(new LiquidityPoolDetails(
                protocol: protocol,
                network: network,
                positionTokenId: tokenId,
                currencyCode: input.CurrencyCode,
                includeUncollectedFeesInValue: input.IncludeUncollectedFeesInValue,
                customRpcUrl: input.CustomRpcUrl,
                initialDepositValue: input.InitialDepositValue,
                initialToken0Amount: input.InitialToken0Amount,
                initialToken1Amount: input.InitialToken1Amount,
                openedDate: input.OpenedDate,
                realizedFeesValue: input.RealizedFeesValue,
                token0Symbol: existingLp.Token0Symbol,
                token1Symbol: existingLp.Token1Symbol,
                token0Address: existingLp.Token0Address,
                token1Address: existingLp.Token1Address,
                token0Decimals: existingLp.Token0Decimals,
                token1Decimals: existingLp.Token1Decimals,
                feeTierBps: existingLp.FeeTierBps,
                tickLower: existingLp.TickLower,
                tickUpper: existingLp.TickUpper,
                currentTick: existingLp.CurrentTick,
                priceLower: existingLp.PriceLower,
                priceUpper: existingLp.PriceUpper,
                currentPrice: existingLp.CurrentPrice,
                invertPriceDisplay: existingLp.InvertPriceDisplay,
                liquidityRaw: existingLp.LiquidityRaw,
                token0Amount: existingLp.Token0Amount,
                token1Amount: existingLp.Token1Amount,
                uncollectedFees0: existingLp.UncollectedFees0,
                uncollectedFees1: existingLp.UncollectedFees1,
                token0PriceUsd: existingLp.Token0PriceUsd,
                token1PriceUsd: existingLp.Token1PriceUsd));
        }

        return Result<IAssetDetails>.Success(new LiquidityPoolDetails(
            protocol: protocol,
            network: network,
            positionTokenId: tokenId,
            currencyCode: input.CurrencyCode,
            includeUncollectedFeesInValue: input.IncludeUncollectedFeesInValue,
            customRpcUrl: input.CustomRpcUrl,
            initialDepositValue: input.InitialDepositValue,
            initialToken0Amount: input.InitialToken0Amount,
            initialToken1Amount: input.InitialToken1Amount,
            openedDate: input.OpenedDate,
            realizedFeesValue: input.RealizedFeesValue));
    }

    private static Result<IAssetDetails> BuildLeveragedDetails(LeveragedPositionDetailsInputDTO leveraged)
    {
        var inputMode = (LeveragedPositionInputMode)leveraged.InputMode;
        var collateralAssetType = (LeveragedPositionCollateralAssetType)leveraged.CollateralAssetType;

        var collateral = leveraged.Collateral;
        var leverage = leveraged.Leverage;

        if (collateralAssetType == LeveragedPositionCollateralAssetType.Fiat
            && inputMode == LeveragedPositionInputMode.ExactPosition
            && leveraged.PositionSize.HasValue && leveraged.PositionSize.Value > 0
            && leveraged.Leverage > 0)
        {
            collateral = leveraged.PositionSize.Value * leveraged.EntryPrice / leveraged.Leverage;
        }
        else if (collateralAssetType == LeveragedPositionCollateralAssetType.Btc)
        {
            var notionalBtcEntry = leveraged.ContractCount * leveraged.ContractSizeUsd / leveraged.EntryPrice;
            leverage = notionalBtcEntry / leveraged.Collateral;
        }

        return Result<IAssetDetails>.Success(new LeveragedPositionDetails(
            collateral: collateral,
            entryPrice: leveraged.EntryPrice,
            leverage: leverage,
            liquidationPrice: leveraged.LiquidationPrice,
            currentPrice: leveraged.CurrentPrice,
            currencyCode: leveraged.CurrencyCode,
            symbol: leveraged.Symbol,
            priceSource: (AssetPriceSource)leveraged.PriceSource,
            isLong: leveraged.IsLong,
            inputMode: inputMode,
            collateralAssetType: collateralAssetType,
            contractCount: leveraged.ContractCount,
            contractSizeUsd: leveraged.ContractSizeUsd));
    }

    private static Result<IAssetDetails> BuildBtcLoanDetails(BtcLoanDetailsInputDTO btcLoan, Asset existingAsset)
    {
        // Preserve existing BTC price if new price is 0 (fetch failed)
        var btcPrice = btcLoan.CurrentBtcPrice;
        if (btcPrice <= 0 && existingAsset.Details is BtcLoanDetails existingLoan)
            btcPrice = existingLoan.CurrentBtcPriceInLoanCurrency;

        var apr = btcLoan.FixedTotalDebt.HasValue
            ? BtcLoanDetails.DeriveAprFromFixedDebt(
                btcLoan.LoanAmount, btcLoan.FixedTotalDebt.Value,
                btcLoan.LoanStartDate, btcLoan.RepaymentDate)
            : btcLoan.Apr;

        var status = (LoanStatus)btcLoan.Status;

        if (existingAsset.Details is BtcLoanDetails existingLoanForUpdate)
        {
            return Result<IAssetDetails>.Success(existingLoanForUpdate.WithUpdatedSetup(
                platformName: btcLoan.PlatformName,
                collateralSats: btcLoan.CollateralSats,
                loanAmount: btcLoan.LoanAmount,
                currencyCode: btcLoan.CurrencyCode,
                apr: apr,
                initialLtv: btcLoan.InitialLtv,
                liquidationLtv: btcLoan.LiquidationLtv,
                marginCallLtv: btcLoan.MarginCallLtv,
                fees: btcLoan.Fees,
                loanStartDate: btcLoan.LoanStartDate,
                repaymentDate: btcLoan.RepaymentDate,
                status: status,
                currentBtcPriceInLoanCurrency: btcPrice,
                fixedTotalDebt: btcLoan.FixedTotalDebt));
        }

        return Result<IAssetDetails>.Success(new BtcLoanDetails(
            platformName: btcLoan.PlatformName,
            collateralSats: btcLoan.CollateralSats,
            loanAmount: btcLoan.LoanAmount,
            currencyCode: btcLoan.CurrencyCode,
            apr: apr,
            initialLtv: btcLoan.InitialLtv,
            liquidationLtv: btcLoan.LiquidationLtv,
            marginCallLtv: btcLoan.MarginCallLtv,
            fees: btcLoan.Fees,
            loanStartDate: btcLoan.LoanStartDate,
            repaymentDate: btcLoan.RepaymentDate,
            status: status,
            currentBtcPriceInLoanCurrency: btcPrice,
            fixedTotalDebt: btcLoan.FixedTotalDebt));
    }
}
