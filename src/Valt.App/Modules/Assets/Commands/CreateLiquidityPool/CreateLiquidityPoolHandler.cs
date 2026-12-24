using Valt.App.Kernel;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Validation;
using Valt.App.Modules.Assets.Contracts;
using Valt.Core.Modules.Assets;
using Valt.Core.Modules.Assets.Contracts;
using Valt.Core.Modules.Assets.Details;

namespace Valt.App.Modules.Assets.Commands.CreateLiquidityPool;

internal sealed class CreateLiquidityPoolHandler : ICommandHandler<CreateLiquidityPoolCommand, string>
{
    private readonly IAssetRepository _assetRepository;
    private readonly ILiquidityPoolStateFetcher _stateFetcher;
    private readonly IValidator<CreateLiquidityPoolCommand> _validator;

    public CreateLiquidityPoolHandler(
        IAssetRepository assetRepository,
        ILiquidityPoolStateFetcher stateFetcher,
        IValidator<CreateLiquidityPoolCommand> validator)
    {
        _assetRepository = assetRepository;
        _stateFetcher = stateFetcher;
        _validator = validator;
    }

    public async Task<Result<string>> HandleAsync(
        CreateLiquidityPoolCommand command,
        CancellationToken ct = default)
    {
        if (AssetCommandHelper.Validate(_validator, command) is { } validationError)
            return Result<string>.Failure(validationError);

        var currencyResult = AssetCommandHelper.TryValidateCurrency(command.CurrencyCode);
        if (currencyResult.IsFailure)
            return Result<string>.Failure(currencyResult.Error!);

        var snapshot = command.Snapshot ?? await _stateFetcher.FetchPositionStateAsync(
            command.Network,
            command.Protocol,
            command.PositionTokenId.Trim(),
            command.CustomRpcUrl,
            ct);

        if (snapshot is null)
        {
            return Result<string>.Failure(
                "POOL_FETCH_FAILED",
                $"Could not fetch {command.Protocol} position #{command.PositionTokenId} on {command.Network}.");
        }

        var details = snapshot.ApplyTo(new LiquidityPoolDetails(
            protocol: command.Protocol,
            network: command.Network,
            positionTokenId: command.PositionTokenId.Trim(),
            currencyCode: command.CurrencyCode,
            includeUncollectedFeesInValue: command.IncludeUncollectedFeesInValue,
            customRpcUrl: command.CustomRpcUrl,
            initialDepositValue: command.InitialDepositValue,
            initialToken0Amount: command.InitialToken0Amount,
            initialToken1Amount: command.InitialToken1Amount,
            openedDate: command.OpenedDate,
            realizedFeesValue: command.RealizedFeesValue));

        var icon = AssetCommandHelper.ResolveIcon(command.Icon);
        var groupId = AssetCommandHelper.ParseGroupId(command.GroupId);

        var asset = Asset.New(
            new AssetName(command.Name),
            details,
            icon,
            command.IncludeInNetWorth,
            command.Visible,
            displayOrder: 0,
            groupId: groupId);

        await _assetRepository.SaveAsync(asset);

        return Result<string>.Success(asset.Id.Value);
    }
}
