using Valt.App.Kernel.Queries;
using Valt.App.Modules.Assets.Contracts;
using Valt.App.Modules.Assets.DTOs;

namespace Valt.App.Modules.Assets.Queries.PreviewLiquidityPool;

internal sealed class PreviewLiquidityPoolHandler : IQueryHandler<PreviewLiquidityPoolQuery, LiquidityPoolSnapshotDTO?>
{
    private readonly ILiquidityPoolStateFetcher _stateFetcher;

    public PreviewLiquidityPoolHandler(ILiquidityPoolStateFetcher stateFetcher)
    {
        _stateFetcher = stateFetcher;
    }

    public Task<LiquidityPoolSnapshotDTO?> HandleAsync(
        PreviewLiquidityPoolQuery query,
        CancellationToken ct = default)
    {
        return _stateFetcher.FetchPositionStateAsync(
            query.Network,
            query.Protocol,
            query.PositionTokenId.Trim(),
            query.CustomRpcUrl,
            ct);
    }
}
