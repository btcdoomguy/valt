using NSubstitute;
using Valt.App.Kernel;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Notifications;
using Valt.App.Modules.Assets.Commands.CreateLiquidityPool;
using Valt.App.Modules.Assets.Commands.RefreshLiquidityPool;
using Valt.Core.Modules.Assets;
using Valt.Infra.Mcp.Notifications;
using Valt.Infra.Mcp.Tools;

namespace Valt.Tests.Infrastructure.Mcp;

[TestFixture]
public class LiquidityPoolMcpToolsTests
{
    [Test]
    public async Task CreateLiquidityPool_DispatchesCommandAndPublishesNotification()
    {
        var dispatcher = Substitute.For<ICommandDispatcher>();
        var publisher = Substitute.For<INotificationPublisher>();

        dispatcher.DispatchAsync(Arg.Any<CreateLiquidityPoolCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<string>.Success("lp-asset-1"));

        var response = await AssetTools.CreateLiquidityPool(
            dispatcher,
            publisher,
            name: "cbBTC/USDC 0.05% (Base)",
            protocol: (int)LiquidityPoolProtocol.UniswapV3,
            network: (int)LiquidityPoolNetwork.Base,
            positionTokenId: "1234567",
            openedDate: "2026-01-15");

        Assert.That(response, Does.Contain("lp-asset-1"));
        await publisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task CreateLiquidityPool_RejectsInvalidOpenedDateFormat()
    {
        var dispatcher = Substitute.For<ICommandDispatcher>();
        var publisher = Substitute.For<INotificationPublisher>();

        var response = await AssetTools.CreateLiquidityPool(
            dispatcher,
            publisher,
            name: "cbBTC/USDC",
            protocol: 0,
            network: 0,
            positionTokenId: "1234567",
            openedDate: "15/01/2026");

        Assert.That(response, Does.StartWith("Error:"));
        await dispatcher.DidNotReceive().DispatchAsync(Arg.Any<CreateLiquidityPoolCommand>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task RefreshLiquidityPool_DispatchesCommandAndPublishesNotification()
    {
        var dispatcher = Substitute.For<ICommandDispatcher>();
        var publisher = Substitute.For<INotificationPublisher>();

        dispatcher.DispatchAsync(Arg.Any<RefreshLiquidityPoolCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<Unit>.Success(Unit.Value));

        var response = await AssetTools.RefreshLiquidityPool(dispatcher, publisher, "lp-asset-1");

        Assert.That(response, Does.Contain("refreshed successfully"));
        await publisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());
    }
}
