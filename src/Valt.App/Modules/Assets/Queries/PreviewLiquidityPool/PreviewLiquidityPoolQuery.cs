using Valt.App.Kernel.Queries;
using Valt.App.Modules.Assets.DTOs;
using Valt.Core.Modules.Assets;

namespace Valt.App.Modules.Assets.Queries.PreviewLiquidityPool;

public sealed record PreviewLiquidityPoolQuery : IQuery<LiquidityPoolSnapshotDTO?>
{
    public required LiquidityPoolNetwork Network { get; init; }
    public required LiquidityPoolProtocol Protocol { get; init; }
    public required string PositionTokenId { get; init; }
    public string? CustomRpcUrl { get; init; }
}
