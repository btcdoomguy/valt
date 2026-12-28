using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NUnit.Framework;
using Valt.App;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Notifications;
using Valt.App.Kernel.Queries;
using Valt.Infra.Mcp.Notifications;
using Valt.Infra.Mcp.Tools;

namespace Valt.Tests.Mcp;

[TestFixture]
public class AvgPriceToolsTests : IntegrationTest
{
    private IQueryDispatcher _queryDispatcher = null!;
    private ICommandDispatcher _commandDispatcher = null!;
    private INotificationPublisher _mockPublisher = null!;

    [OneTimeSetUp]
    public void AddApplicationLayer()
    {
        _serviceCollection.AddValtApp();
        RebuildServiceProvider();
    }

    [SetUp]
    public new void SetUp()
    {
        _queryDispatcher = _serviceProvider.GetRequiredService<IQueryDispatcher>();
        _commandDispatcher = _serviceProvider.GetRequiredService<ICommandDispatcher>();
        _mockPublisher = Substitute.For<INotificationPublisher>();

        _localDatabase.GetAvgPriceProfiles().DeleteAll();
        _localDatabase.GetAvgPriceLines().DeleteAll();
    }

    private async Task<(string ProfileId, string Line1Id, string Line2Id)> SeedProfileWithTwoBuyLinesAsync(
        string line2Date = "2026-02-10")
    {
        var noOpPublisher = Substitute.For<INotificationPublisher>();

        var profileResult = await AvgPriceTools.CreateBrazilianRuleProfile(
            _commandDispatcher,
            noOpPublisher,
            name: "BTC Stack",
            assetName: "Bitcoin",
            precision: 8,
            currencyCode: "USD");

        Assert.That(profileResult, Does.StartWith("Profile created with ID: "));
        var profileId = profileResult.Split("ID: ")[1].Trim();

        var line1Result = await AvgPriceTools.AddBuyLine(
            _commandDispatcher,
            noOpPublisher,
            profileId,
            date: "2026-01-10",
            quantity: 0.1m,
            amount: 5_000m);

        var line2Result = await AvgPriceTools.AddBuyLine(
            _commandDispatcher,
            noOpPublisher,
            profileId,
            date: line2Date,
            quantity: 0.2m,
            amount: 12_000m);

        var line1Id = line1Result.Split("ID: ")[1].Trim();
        var line2Id = line2Result.Split("ID: ")[1].Trim();

        return (profileId, line1Id, line2Id);
    }

    [Test]
    public async Task GetAvgPriceTotals_ReturnsExpectedTotalsForSeededYear()
    {
        // Arrange
        var (profileId, _, _) = await SeedProfileWithTwoBuyLinesAsync();

        // Act
        var totals = await AvgPriceTools.GetAvgPriceTotals(_queryDispatcher, profileId, 2026);

        // Assert
        Assert.That(totals, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(totals.Year, Is.EqualTo(2026));
            Assert.That(totals.YearlyTotals.AmountBought, Is.EqualTo(17_000m));
            Assert.That(totals.YearlyTotals.AmountSold, Is.EqualTo(0m));
            Assert.That(totals.MonthlyTotals.Any(m => m.Month.Month == 1 && m.Values.AmountBought == 5_000m), Is.True);
            Assert.That(totals.MonthlyTotals.Any(m => m.Month.Month == 2 && m.Values.AmountBought == 12_000m), Is.True);
        });
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task MoveLine_UpAndDown_ReordersLinesAndPublishesNotification()
    {
        // Arrange: two lines on the same date so DisplayOrder can be reordered
        var (profileId, line1Id, line2Id) = await SeedProfileWithTwoBuyLinesAsync(line2Date: "2026-01-10");

        var initialLines = await AvgPriceTools.GetProfileLines(_queryDispatcher, profileId);
        Assert.That(initialLines.Select(l => l.Id).ToArray(), Is.EqualTo(new[] { line1Id, line2Id }));

        // Act: move line2 up (direction = 0)
        var moveUpResult = await AvgPriceTools.MoveLine(
            _commandDispatcher, _mockPublisher, profileId, line2Id, direction: 0);
        var afterMoveUp = await AvgPriceTools.GetProfileLines(_queryDispatcher, profileId);

        // Assert after move up
        Assert.Multiple(() =>
        {
            Assert.That(moveUpResult, Is.EqualTo($"Line {line2Id} moved up successfully"));
            Assert.That(afterMoveUp.Select(l => l.Id).ToArray(), Is.EqualTo(new[] { line2Id, line1Id }));
        });

        // Act: move line2 back down (direction = 1)
        var moveDownResult = await AvgPriceTools.MoveLine(
            _commandDispatcher, _mockPublisher, profileId, line2Id, direction: 1);
        var afterMoveDown = await AvgPriceTools.GetProfileLines(_queryDispatcher, profileId);

        // Assert after move down
        Assert.Multiple(() =>
        {
            Assert.That(moveDownResult, Is.EqualTo($"Line {line2Id} moved down successfully"));
            Assert.That(afterMoveDown.Select(l => l.Id).ToArray(), Is.EqualTo(new[] { line1Id, line2Id }));
        });

        await _mockPublisher.Received(2).PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [TestCase(2)]
    [TestCase(-1)]
    public async Task MoveLine_InvalidDirection_ReturnsErrorWithoutPublishing(int invalidDirection)
    {
        // Arrange
        var (profileId, line1Id, _) = await SeedProfileWithTwoBuyLinesAsync();

        // Act
        var result = await AvgPriceTools.MoveLine(
            _commandDispatcher, _mockPublisher, profileId, line1Id, direction: invalidDirection);

        // Assert
        Assert.That(result, Is.EqualTo("Error: Direction must be 0 (Up) or 1 (Down)"));
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task MoveLine_NonExistentProfileOrLine_ReturnsErrorWithoutPublishing()
    {
        // Arrange
        var (profileId, _, _) = await SeedProfileWithTwoBuyLinesAsync();

        // Act
        var missingProfileResult = await AvgPriceTools.MoveLine(
            _commandDispatcher, _mockPublisher, "000000000000000000000000", "000000000000000000000001", direction: 0);
        var missingLineResult = await AvgPriceTools.MoveLine(
            _commandDispatcher, _mockPublisher, profileId, "000000000000000000000001", direction: 1);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(missingProfileResult, Does.StartWith("Error:"));
            Assert.That(missingLineResult, Does.StartWith("Error:"));
        });
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }
}
