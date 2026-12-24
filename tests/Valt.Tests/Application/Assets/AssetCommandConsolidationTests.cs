using Valt.App.Modules.Assets.Commands.CreateLiquidityPool;
using Valt.App.Modules.Assets.DTOs;
using Valt.Core.Modules.Assets;
using Valt.Core.Modules.Assets.Details;
using Valt.Infra.Modules.Assets.LiquidityPools.Rpc;
using Valt.Tests.Builders;

namespace Valt.Tests.Application.Assets;

[TestFixture]
public class AssetCommandConsolidationTests
{
    [Test]
    public void LiquidityPoolSupportMatrix_MatchesChainRegistryAndValidatorForAllCombinations()
    {
        var validator = new CreateLiquidityPoolValidator();

        foreach (var protocol in Enum.GetValues<LiquidityPoolProtocol>())
        {
            foreach (var network in Enum.GetValues<LiquidityPoolNetwork>())
            {
                var matrixSupported = LiquidityPoolSupportMatrix.IsSupported(protocol, network);
                var registrySupported = ChainRegistry.IsSupported(protocol, network);
                Assert.That(matrixSupported, Is.EqualTo(registrySupported),
                    $"Mismatch for {protocol} on {network}");

                var message = LiquidityPoolSupportMatrix.GetUnsupportedMessage(protocol, network);
                var command = new CreateLiquidityPoolCommand
                {
                    Name = "Test LP",
                    Protocol = protocol,
                    Network = network,
                    PositionTokenId = "123",
                    CurrencyCode = "USD"
                };

                var validation = validator.Validate(command);
                if (matrixSupported)
                {
                    Assert.That(message, Is.Null);
                    Assert.That(validation.IsValid, Is.True, $"Expected valid for {protocol} on {network}");
                }
                else
                {
                    Assert.That(message, Is.Not.Null.And.Not.Empty);
                    Assert.That(validation.IsValid, Is.False);
                    Assert.That(validation.Errors.TryGetValue("Network", out var networkErrors), Is.True);
                    Assert.That(networkErrors, Does.Contain(message));
                }
            }
        }
    }

    [Test]
    public void LiquidityPoolSnapshotDTO_ApplyTo_MapsAll21PoolStateFields()
    {
        var original = new LiquidityPoolDetails(
            protocol: LiquidityPoolProtocol.UniswapV3,
            network: LiquidityPoolNetwork.Base,
            positionTokenId: "999",
            currencyCode: "USD",
            includeUncollectedFeesInValue: true,
            customRpcUrl: "https://custom.rpc",
            initialDepositValue: 1000m,
            initialToken0Amount: 0.5m,
            initialToken1Amount: 500m,
            openedDate: new DateOnly(2025, 1, 15),
            realizedFeesValue: 25m);

        var snapshot = new LiquidityPoolSnapshotDTO
        {
            Protocol = LiquidityPoolProtocol.UniswapV3,
            Network = LiquidityPoolNetwork.Base,
            PositionTokenId = "999",
            Token0Symbol = "WETH",
            Token1Symbol = "USDC",
            Token0Address = "0x4200000000000000000000000000000000000006",
            Token1Address = "0x833589fCD6eDb6E08f4c7C32D4f71b54bdA02913",
            Token0Decimals = 18,
            Token1Decimals = 6,
            FeeTierBps = 500,
            TickLower = -200000,
            TickUpper = -190000,
            CurrentTick = -195000,
            PriceLower = 1800m,
            PriceUpper = 3200m,
            CurrentPrice = 2500m,
            InvertPriceDisplay = true,
            LiquidityRaw = "123456789012345",
            Token0Amount = 0.4m,
            Token1Amount = 1200m,
            UncollectedFees0 = 0.01m,
            UncollectedFees1 = 15.5m,
            Token0PriceUsd = 2500m,
            Token1PriceUsd = 1m,
            PositionValueUsd = 2200m,
            UncollectedFeesUsd = 40.5m,
            RangeStatus = LiquidityPoolRangeStatus.InRange,
            SuggestedName = "WETH/USDC LP"
        };

        var updated = snapshot.ApplyTo(original);

        Assert.Multiple(() =>
        {
            Assert.That(updated.Protocol, Is.EqualTo(original.Protocol));
            Assert.That(updated.Network, Is.EqualTo(original.Network));
            Assert.That(updated.PositionTokenId, Is.EqualTo(original.PositionTokenId));
            Assert.That(updated.CurrencyCode, Is.EqualTo(original.CurrencyCode));
            Assert.That(updated.IncludeUncollectedFeesInValue, Is.EqualTo(original.IncludeUncollectedFeesInValue));
            Assert.That(updated.CustomRpcUrl, Is.EqualTo(original.CustomRpcUrl));
            Assert.That(updated.InitialDepositValue, Is.EqualTo(original.InitialDepositValue));
            Assert.That(updated.InitialToken0Amount, Is.EqualTo(original.InitialToken0Amount));
            Assert.That(updated.InitialToken1Amount, Is.EqualTo(original.InitialToken1Amount));
            Assert.That(updated.OpenedDate, Is.EqualTo(original.OpenedDate));
            Assert.That(updated.RealizedFeesValue, Is.EqualTo(original.RealizedFeesValue));

            Assert.That(updated.Token0Symbol, Is.EqualTo(snapshot.Token0Symbol));
            Assert.That(updated.Token1Symbol, Is.EqualTo(snapshot.Token1Symbol));
            Assert.That(updated.Token0Address, Is.EqualTo(snapshot.Token0Address));
            Assert.That(updated.Token1Address, Is.EqualTo(snapshot.Token1Address));
            Assert.That(updated.Token0Decimals, Is.EqualTo(snapshot.Token0Decimals));
            Assert.That(updated.Token1Decimals, Is.EqualTo(snapshot.Token1Decimals));
            Assert.That(updated.FeeTierBps, Is.EqualTo(snapshot.FeeTierBps));
            Assert.That(updated.TickLower, Is.EqualTo(snapshot.TickLower));
            Assert.That(updated.TickUpper, Is.EqualTo(snapshot.TickUpper));
            Assert.That(updated.CurrentTick, Is.EqualTo(snapshot.CurrentTick));
            Assert.That(updated.PriceLower, Is.EqualTo(snapshot.PriceLower));
            Assert.That(updated.PriceUpper, Is.EqualTo(snapshot.PriceUpper));
            Assert.That(updated.CurrentPrice, Is.EqualTo(snapshot.CurrentPrice));
            Assert.That(updated.InvertPriceDisplay, Is.EqualTo(snapshot.InvertPriceDisplay));
            Assert.That(updated.LiquidityRaw, Is.EqualTo(snapshot.LiquidityRaw));
            Assert.That(updated.Token0Amount, Is.EqualTo(snapshot.Token0Amount));
            Assert.That(updated.Token1Amount, Is.EqualTo(snapshot.Token1Amount));
            Assert.That(updated.UncollectedFees0, Is.EqualTo(snapshot.UncollectedFees0));
            Assert.That(updated.UncollectedFees1, Is.EqualTo(snapshot.UncollectedFees1));
            Assert.That(updated.Token0PriceUsd, Is.EqualTo(snapshot.Token0PriceUsd));
            Assert.That(updated.Token1PriceUsd, Is.EqualTo(snapshot.Token1PriceUsd));
        });
    }
}

[TestFixture]
public class AssetQueryFilteringTests : DatabaseTest
{
    [Test]
    public async Task GetActiveUnsoldAsync_ExcludesSoldAssets()
    {
        var active = AssetBuilder.AnAsset()
            .WithName("Active Stock")
            .WithBasicDetails(AssetTypes.Stock, 10m, "AAPL", AssetPriceSource.Manual, 100m, "USD")
            .Build();

        var sold = AssetBuilder.AnAsset()
            .WithName("Sold Stock")
            .WithBasicDetails(AssetTypes.Stock, 5m, "MSFT", AssetPriceSource.Manual, 200m, "USD")
            .WithSold(true)
            .WithDateSold(new DateOnly(2025, 1, 10))
            .Build();

        await _assetRepository.SaveAsync(active);
        await _assetRepository.SaveAsync(sold);

        var result = await _assetRepository.GetActiveUnsoldAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Select(a => a.Name.Value), Does.Contain("Active Stock").And.Not.Contain("Sold Stock"));
            Assert.That(result.All(a => !a.IsSold), Is.True);
        });
    }

    [Test]
    public async Task AssetQueries_TargetedQueriesAndSummary_FilterInDatabase()
    {
        var netWorthStock = AssetBuilder.AnAsset()
            .WithName("NetWorth Stock")
            .WithBasicDetails(AssetTypes.Stock, 10m, "AAPL", AssetPriceSource.Manual, 100m, "USD")
            .WithIncludeInNetWorth(true)
            .Build();

        var excludedStock = AssetBuilder.AnAsset()
            .WithName("Excluded Stock")
            .WithBasicDetails(AssetTypes.Stock, 5m, "TSLA", AssetPriceSource.Manual, 100m, "USD")
            .WithIncludeInNetWorth(false)
            .Build();

        var activeLoan = AssetBuilder.AnAsset()
            .WithName("Active Loan")
            .WithBtcLoanDetails(currencyCode: "USD", loanAmount: 500m)
            .WithIncludeInNetWorth(true)
            .Build();

        var soldLoan = AssetBuilder.AnAsset()
            .WithName("Sold Loan")
            .WithBtcLoanDetails(currencyCode: "USD", loanAmount: 300m)
            .WithSold(true)
            .WithDateSold(new DateOnly(2025, 2, 1))
            .Build();

        await _assetRepository.SaveAsync(netWorthStock);
        await _assetRepository.SaveAsync(excludedStock);
        await _assetRepository.SaveAsync(activeLoan);
        await _assetRepository.SaveAsync(soldLoan);

        var byType = await _assetQueries.GetByTypeAsync(AssetTypes.BtcLoan);
        Assert.That(byType.Select(a => a.Name), Is.EqualTo(new[] { "Active Loan" }));

        var netWorthActive = await _assetQueries.GetNetWorthActiveAsync();
        Assert.That(netWorthActive.Select(a => a.Name), Is.EquivalentTo(new[] { "NetWorth Stock", "Active Loan" }));

        var summary = await _assetQueries.GetSummaryAsync("USD");
        Assert.Multiple(() =>
        {
            Assert.That(summary.TotalAssets, Is.EqualTo(3));
            Assert.That(summary.AssetsIncludedInNetWorth, Is.EqualTo(2));
        });
    }
}
