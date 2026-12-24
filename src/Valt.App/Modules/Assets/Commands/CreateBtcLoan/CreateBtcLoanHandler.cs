using Valt.App.Kernel;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Validation;
using Valt.Core.Modules.Assets;
using Valt.Core.Modules.Assets.Contracts;
using Valt.Core.Modules.Assets.Details;

namespace Valt.App.Modules.Assets.Commands.CreateBtcLoan;

internal sealed class CreateBtcLoanHandler : ICommandHandler<CreateBtcLoanCommand, CreateBtcLoanResult>
{
    private readonly IAssetRepository _assetRepository;
    private readonly IValidator<CreateBtcLoanCommand> _validator;

    public CreateBtcLoanHandler(
        IAssetRepository assetRepository,
        IValidator<CreateBtcLoanCommand> validator)
    {
        _assetRepository = assetRepository;
        _validator = validator;
    }

    public async Task<Result<CreateBtcLoanResult>> HandleAsync(
        CreateBtcLoanCommand command,
        CancellationToken ct = default)
    {
        if (AssetCommandHelper.Validate(_validator, command) is { } validationError)
            return Result<CreateBtcLoanResult>.Failure(validationError);

        var currencyResult = AssetCommandHelper.TryValidateCurrency(command.CurrencyCode);
        if (currencyResult.IsFailure)
            return Result<CreateBtcLoanResult>.Failure(currencyResult.Error!);

        var assetName = new AssetName(command.Name);

        var apr = command.FixedTotalDebt.HasValue
            ? BtcLoanDetails.DeriveAprFromFixedDebt(
                command.LoanAmount, command.FixedTotalDebt.Value,
                command.LoanStartDate, command.RepaymentDate)
            : command.Apr;

        var details = new BtcLoanDetails(
            platformName: command.PlatformName,
            collateralSats: command.CollateralSats,
            loanAmount: command.LoanAmount,
            currencyCode: command.CurrencyCode,
            apr: apr,
            initialLtv: command.InitialLtv,
            liquidationLtv: command.LiquidationLtv,
            marginCallLtv: command.MarginCallLtv,
            fees: command.Fees,
            loanStartDate: command.LoanStartDate,
            repaymentDate: command.RepaymentDate,
            status: LoanStatus.Active,
            currentBtcPriceInLoanCurrency: command.CurrentBtcPrice,
            fixedTotalDebt: command.FixedTotalDebt);

        var icon = AssetCommandHelper.ResolveIcon(command.Icon);

        var asset = Asset.New(
            assetName,
            details,
            icon,
            command.IncludeInNetWorth,
            command.Visible);

        await _assetRepository.SaveAsync(asset);

        return Result<CreateBtcLoanResult>.Success(
            new CreateBtcLoanResult(asset.Id.Value));
    }
}
