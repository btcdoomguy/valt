using Valt.App.Kernel.Commands;
using Valt.App.Modules.Assets.DTOs;
using Valt.Core.Modules.Assets;

namespace Valt.App.Modules.Assets.Commands.CreateLiquidityPool;

public sealed record CreateLiquidityPoolCommand : ICommand<string>
{
    public required string Name { get; init; }
    public required LiquidityPoolProtocol Protocol { get; init; }
    public required LiquidityPoolNetwork Network { get; init; }
    public required string PositionTokenId { get; init; }
    public string CurrencyCode { get; init; } = "USD";
    public string? CustomRpcUrl { get; init; }
    public bool IncludeUncollectedFeesInValue { get; init; } = true;
    public decimal? InitialDepositValue { get; init; }
    public decimal? InitialToken0Amount { get; init; }
    public decimal? InitialToken1Amount { get; init; }
    public DateOnly? OpenedDate { get; init; }
    public decimal RealizedFeesValue { get; init; }
    public string? Icon { get; init; }
    public bool IncludeInNetWorth { get; init; } = true;
    public bool Visible { get; init; } = true;
    public string? GroupId { get; init; }
    public LiquidityPoolSnapshotDTO? Snapshot { get; init; }
}
