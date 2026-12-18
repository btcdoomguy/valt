using Valt.App.Kernel;
using Valt.App.Kernel.Commands;

namespace Valt.App.Modules.Assets.Commands.RefreshLiquidityPool;

public sealed record RefreshLiquidityPoolCommand : ICommand<Unit>
{
    public required string AssetId { get; init; }
}
