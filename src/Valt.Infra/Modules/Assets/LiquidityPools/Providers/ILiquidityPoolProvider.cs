using Valt.Core.Modules.Assets;

namespace Valt.Infra.Modules.Assets.LiquidityPools.Providers;

internal interface ILiquidityPoolProvider
{
    LiquidityPoolProtocol Protocol { get; }

    Task<RawLiquidityPoolPosition?> FetchRawPositionAsync(
        LiquidityPoolNetwork network,
        string positionTokenId,
        string? customRpcUrl = null,
        CancellationToken ct = default);
}
