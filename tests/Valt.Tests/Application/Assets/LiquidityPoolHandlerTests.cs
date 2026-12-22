using NSubstitute;
using Valt.App.Modules.Assets.Commands.CreateLiquidityPool;
using Valt.App.Modules.Assets.Commands.EditAsset;
using Valt.App.Modules.Assets.Commands.RefreshLiquidityPool;
using Valt.App.Modules.Assets.Contracts;
using Valt.App.Modules.Assets.DTOs;
using Valt.App.Modules.Assets.Queries.PreviewLiquidityPool;
using Valt.Core.Modules.Assets;
using Valt.Core.Modules.Assets.Details;
using Valt.Infra.Modules.Assets.Queries;

namespace Valt.Tests.Application.Assets;

[TestFixture]
public class LiquidityPoolHandlerTests : DatabaseTest
{
    private ILiquidityPoolStateFetcher _fetcher = null!;
    private AssetQueries _queries = null!;

    [SetUp]
    public void SetUpHandlers()
    {
        _fetcher = Substitute.For<ILiquidityPoolStateFetcher>();
        _queries = new AssetQueries(_localDatabase);
    }

    [TearDown]
    public async Task TearDownAssets()
    {
        var existing = await _assetRepository.GetAllAsync();
        foreach (var asset in existing)
            await _assetRepository.DeleteAsync(asset);
    }

    private static LiquidityPoolSnapshotDTO CreateSampleSnapshot(
        decimal token0Amount = 0.04m,
        decimal token1Amount = 1800m,
        decimal fees0 = 0.0005m,
        decimal fees1 = 60m)
    {
        return new LiquidityPoolSnapshotDTO
        {
            Protocol = LiquidityPoolProtocol.UniswapV3,
            Network = LiquidityPoolNetwork.Base,
            PositionTokenId = "1234567",
            Token0Symbol = "cbBTC",
            Token1Symbol = "USDC",
            Token0Address = "0xcbb7c0000ab88b473b1f5afd9ef808440eed33bf",
            Token1Address = "0x833589fcd6edb6e08f4c7c32d4f71b54bda02913",
            Token0Decimals = 8,
            Token1Decimals = 6,
            FeeTierBps = 500,
            TickLower = 110000,
            TickUpper = 115000,
            CurrentTick = 112000,
            PriceLower = 70000m,
            PriceUpper = 90000m,
            CurrentPrice = 80000m,
            InvertPriceDisplay = false,
            LiquidityRaw = "500000000000",
            Token0Amount = token0Amount,
            Token1Amount = token1Amount,
            UncollectedFees0 = fees0,
            UncollectedFees1 = fees1,
            Token0PriceUsd = 80000m,
            Token1PriceUsd = 1m,
            PositionValueUsd = Math.Round(token0Amount * 80000m + token1Amount, 2),
            UncollectedFeesUsd = Math.Round(fees0 * 80000m + fees1, 2),
            RangeStatus = LiquidityPoolRangeStatus.InRange,
            SuggestedName = "cbBTC/USDC 0.05% (Base)"
        };
    }

    [Test]
    public async Task CreateLiquidityPoolHandler_FetchesAndPersistsPosition()
    {
        var snapshot = CreateSampleSnapshot();
        _fetcher.FetchPositionStateAsync(LiquidityPoolNetwork.Base, LiquidityPoolProtocol.UniswapV3, "1234567", null, Arg.Any<CancellationToken>())
            .Returns(snapshot);

        var handler = new CreateLiquidityPoolHandler(_assetRepository, _fetcher, new CreateLiquidityPoolValidator());
        var result = await handler.HandleAsync(new CreateLiquidityPoolCommand
        {
            Name = "cbBTC/USDC Base",
            Protocol = LiquidityPoolProtocol.UniswapV3,
            Network = LiquidityPoolNetwork.Base,
            PositionTokenId = "1234567",
            IncludeUncollectedFeesInValue = true,
            InitialDepositValue = 4800m
        });

        Assert.That(result.IsSuccess, Is.True);
        var dto = await _queries.GetByIdAsync(result.Value!);
        Assert.That(dto, Is.Not.Null);
        Assert.That(dto!.AssetTypeId, Is.EqualTo((int)AssetTypes.LiquidityPool));
        Assert.That(dto.Token0Symbol, Is.EqualTo("cbBTC"));
        Assert.That(dto.PositionValue, Is.EqualTo(5000m));
        Assert.That(dto.UncollectedFeesValue, Is.EqualTo(100m));
        Assert.That(dto.CurrentValue, Is.EqualTo(5100m));
        Assert.That(dto.PnL, Is.EqualTo(300m));
    }

    [Test]
    public async Task CreateLiquidityPoolValidator_RejectsUnsupportedV4PolygonAndInvalidTokenId()
    {
        var handler = new CreateLiquidityPoolHandler(_assetRepository, _fetcher, new CreateLiquidityPoolValidator());
        var result = await handler.HandleAsync(new CreateLiquidityPoolCommand
        {
            Name = "Invalid Pool",
            Protocol = LiquidityPoolProtocol.UniswapV4,
            Network = LiquidityPoolNetwork.Polygon,
            PositionTokenId = "not-a-number"
        });

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error!.Code, Is.EqualTo("VALIDATION_FAILED"));
    }

    [TestCase(LiquidityPoolProtocol.PancakeSwapV3, LiquidityPoolNetwork.Base)]
    [TestCase(LiquidityPoolProtocol.PancakeSwapV3, LiquidityPoolNetwork.Ethereum)]
    [TestCase(LiquidityPoolProtocol.PancakeSwapV3, LiquidityPoolNetwork.Arbitrum)]
    [TestCase(LiquidityPoolProtocol.SushiSwapV3, LiquidityPoolNetwork.Base)]
    [TestCase(LiquidityPoolProtocol.SushiSwapV3, LiquidityPoolNetwork.Ethereum)]
    [TestCase(LiquidityPoolProtocol.SushiSwapV3, LiquidityPoolNetwork.Arbitrum)]
    [TestCase(LiquidityPoolProtocol.SushiSwapV3, LiquidityPoolNetwork.Polygon)]
    [TestCase(LiquidityPoolProtocol.SushiSwapV3, LiquidityPoolNetwork.Optimism)]
    [TestCase(LiquidityPoolProtocol.AerodromeSlipstream, LiquidityPoolNetwork.Base)]
    [TestCase(LiquidityPoolProtocol.VelodromeSlipstream, LiquidityPoolNetwork.Optimism)]
    [TestCase(LiquidityPoolProtocol.HyperSwapV3, LiquidityPoolNetwork.HyperEvm)]
    public void CreateLiquidityPoolValidator_AllowsSupportedProtocolNetworkPairs(
        LiquidityPoolProtocol protocol,
        LiquidityPoolNetwork network)
    {
        var validator = new CreateLiquidityPoolValidator();
        var result = validator.Validate(new CreateLiquidityPoolCommand
        {
            Name = "Valid Pool",
            Protocol = protocol,
            Network = network,
            PositionTokenId = "123456"
        });

        Assert.That(result.IsValid, Is.True);
    }

    [TestCase(LiquidityPoolProtocol.PancakeSwapV3, LiquidityPoolNetwork.Polygon)]
    [TestCase(LiquidityPoolProtocol.PancakeSwapV3, LiquidityPoolNetwork.Optimism)]
    [TestCase(LiquidityPoolProtocol.AerodromeSlipstream, LiquidityPoolNetwork.Ethereum)]
    [TestCase(LiquidityPoolProtocol.AerodromeSlipstream, LiquidityPoolNetwork.Arbitrum)]
    [TestCase(LiquidityPoolProtocol.AerodromeSlipstream, LiquidityPoolNetwork.Polygon)]
    [TestCase(LiquidityPoolProtocol.AerodromeSlipstream, LiquidityPoolNetwork.Optimism)]
    [TestCase(LiquidityPoolProtocol.VelodromeSlipstream, LiquidityPoolNetwork.Base)]
    [TestCase(LiquidityPoolProtocol.VelodromeSlipstream, LiquidityPoolNetwork.Ethereum)]
    [TestCase(LiquidityPoolProtocol.VelodromeSlipstream, LiquidityPoolNetwork.Arbitrum)]
    [TestCase(LiquidityPoolProtocol.VelodromeSlipstream, LiquidityPoolNetwork.Polygon)]
    [TestCase(LiquidityPoolProtocol.HyperSwapV3, LiquidityPoolNetwork.Base)]
    [TestCase(LiquidityPoolProtocol.UniswapV3, LiquidityPoolNetwork.HyperEvm)]
    [TestCase(LiquidityPoolProtocol.SushiSwapV3, LiquidityPoolNetwork.HyperEvm)]
    public void CreateLiquidityPoolValidator_RejectsUnsupportedProtocolNetworkPairs(
        LiquidityPoolProtocol protocol,
        LiquidityPoolNetwork network)
    {
        var validator = new CreateLiquidityPoolValidator();
        var result = validator.Validate(new CreateLiquidityPoolCommand
        {
            Name = "Unsupported Pool",
            Protocol = protocol,
            Network = network,
            PositionTokenId = "123456"
        });

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Errors.ContainsKey("Network"), Is.True);
    }

    [Test]
    public async Task RefreshLiquidityPoolHandler_UpdatesBalancesAndFees()
    {
        var createHandler = new CreateLiquidityPoolHandler(_assetRepository, _fetcher, new CreateLiquidityPoolValidator());
        var created = await createHandler.HandleAsync(new CreateLiquidityPoolCommand
        {
            Name = "cbBTC/USDC",
            Protocol = LiquidityPoolProtocol.UniswapV3,
            Network = LiquidityPoolNetwork.Base,
            PositionTokenId = "1234567",
            Snapshot = CreateSampleSnapshot(fees1: 60m)
        });

        _fetcher.FetchPositionStateAsync(LiquidityPoolNetwork.Base, LiquidityPoolProtocol.UniswapV3, "1234567", null, Arg.Any<CancellationToken>())
            .Returns(CreateSampleSnapshot(fees1: 160m));

        var refreshHandler = new RefreshLiquidityPoolHandler(_assetRepository, _fetcher);
        var refreshResult = await refreshHandler.HandleAsync(new RefreshLiquidityPoolCommand { AssetId = created.Value! });

        Assert.That(refreshResult.IsSuccess, Is.True);
        var dto = await _queries.GetByIdAsync(created.Value!);
        Assert.That(dto!.UncollectedFees1, Is.EqualTo(160m));
        Assert.That(dto.UncollectedFeesValue, Is.EqualTo(200m));
        Assert.That(dto.CurrentValue, Is.EqualTo(5200m));
    }

    [Test]
    public async Task EditAssetHandler_TogglesIncludeFeesInNetWorthAndPreservesOnChainState()
    {
        var createHandler = new CreateLiquidityPoolHandler(_assetRepository, _fetcher, new CreateLiquidityPoolValidator());
        var created = await createHandler.HandleAsync(new CreateLiquidityPoolCommand
        {
            Name = "cbBTC/USDC",
            Protocol = LiquidityPoolProtocol.UniswapV3,
            Network = LiquidityPoolNetwork.Base,
            PositionTokenId = "1234567",
            IncludeUncollectedFeesInValue = true,
            Snapshot = CreateSampleSnapshot()
        });

        var fiatRates = new Dictionary<string, decimal> { ["USD"] = 1m };
        var summaryWithFees = await _queries.GetSummaryAsync("USD", btcPriceUsd: 80000m, fiatRates: fiatRates);
        Assert.That(summaryWithFees.TotalValueInMainCurrency, Is.EqualTo(5100m));

        var editHandler = new EditAssetHandler(_assetRepository, new EditAssetValidator(), _fetcher);
        var editResult = await editHandler.HandleAsync(new EditAssetCommand
        {
            AssetId = created.Value!,
            Name = "cbBTC/USDC Edited",
            IncludeInNetWorth = true,
            Visible = true,
            Details = new LiquidityPoolDetailsInputDTO
            {
                CurrencyCode = "USD",
                Protocol = (int)LiquidityPoolProtocol.UniswapV3,
                Network = (int)LiquidityPoolNetwork.Base,
                PositionTokenId = "1234567",
                IncludeUncollectedFeesInValue = false,
                RealizedFeesValue = 250m
            }
        });

        Assert.That(editResult.IsSuccess, Is.True);
        var summaryWithoutFees = await _queries.GetSummaryAsync("USD", btcPriceUsd: 80000m, fiatRates: fiatRates);
        Assert.That(summaryWithoutFees.TotalValueInMainCurrency, Is.EqualTo(5000m));

        var dto = await _queries.GetByIdAsync(created.Value!);
        Assert.That(dto!.Token0Symbol, Is.EqualTo("cbBTC"));
        Assert.That(dto.RealizedFeesValue, Is.EqualTo(250m));
    }

    [Test]
    public async Task PreviewLiquidityPoolHandler_ReturnsSnapshotFromFetcher()
    {
        var snapshot = CreateSampleSnapshot();
        _fetcher.FetchPositionStateAsync(LiquidityPoolNetwork.Base, LiquidityPoolProtocol.UniswapV3, "1234567", null, Arg.Any<CancellationToken>())
            .Returns(snapshot);

        var handler = new PreviewLiquidityPoolHandler(_fetcher);
        var result = await handler.HandleAsync(new PreviewLiquidityPoolQuery
        {
            Network = LiquidityPoolNetwork.Base,
            Protocol = LiquidityPoolProtocol.UniswapV3,
            PositionTokenId = "1234567"
        });

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.SuggestedName, Is.EqualTo("cbBTC/USDC 0.05% (Base)"));
    }
}
