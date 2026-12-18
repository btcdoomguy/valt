using Valt.App.Modules.Assets.DTOs;
using Valt.Core.Modules.Assets;

namespace Valt.App.Modules.Assets.Contracts;

public interface ILiquidityPoolStateFetcher
{
    Task<LiquidityPoolSnapshotDTO?> FetchPositionStateAsync(
        LiquidityPoolNetwork network,
        LiquidityPoolProtocol protocol,
        string positionTokenId,
        string? customRpcUrl = null,
        CancellationToken ct = default);
}
