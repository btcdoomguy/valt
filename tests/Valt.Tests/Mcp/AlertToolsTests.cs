using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NUnit.Framework;
using Valt.App;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Notifications;
using Valt.App.Kernel.Queries;
using Valt.App.Modules.Alerts.Contracts;
using Valt.App.Modules.Alerts.DTOs;
using Valt.Core.Common;
using Valt.Core.Kernel.Abstractions.Time;
using Valt.Core.Modules.Budget.FixedExpenses;
using Valt.Infra.Mcp.Notifications;
using Valt.Infra.Mcp.Tools;
using Valt.Infra.Settings;
using Valt.Tests.Builders;

namespace Valt.Tests.Mcp;

[TestFixture]
public class AlertToolsTests : IntegrationTest
{
    private static readonly DateTime FixedUtcNow = new(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);

    private IQueryDispatcher _queryDispatcher = null!;
    private ICommandDispatcher _commandDispatcher = null!;
    private INotificationPublisher _mockPublisher = null!;

    [OneTimeSetUp]
    public void AddApplicationLayer()
    {
        _serviceCollection.AddValtApp();
        ReplaceService<IClock>(new FakeClock(FixedUtcNow));
    }

    [SetUp]
    public new void SetUp()
    {
        _queryDispatcher = _serviceProvider.GetRequiredService<IQueryDispatcher>();
        _commandDispatcher = _serviceProvider.GetRequiredService<ICommandDispatcher>();
        _mockPublisher = Substitute.For<INotificationPublisher>();

        _localDatabase.GetAlertAcknowledgements().DeleteAll();
        _localDatabase.GetFixedExpenses().DeleteAll();
        _localDatabase.GetCategories().DeleteAll();
        _localDatabase.GetTransactions().DeleteAll();
        _localDatabase.GetAccounts().DeleteAll();
        _localDatabase.GetAssets().DeleteAll();
        _localDatabase.GetGoals().DeleteAll();
    }

    private string SeedDueTodayFixedExpense(string name = "Rent")
    {
        var category = CategoryBuilder.ACategory()
            .WithName("Housing")
            .Build();
        _localDatabase.GetCategories().Insert(category);

        var fixedExpense = FixedExpenseBuilder.AFixedExpenseWithCurrency(FiatCurrency.Usd)
            .WithName(name)
            .WithCategoryId(new(category.Id.ToString()))
            .WithFixedAmountRange(1500m, FixedExpensePeriods.Monthly, new DateOnly(2026, 6, 1), 15)
            .Build();
        _localDatabase.GetFixedExpenses().Insert(fixedExpense);

        return $"FixedExpense:{fixedExpense.Id}:2026-06";
    }

    [Test]
    public void AlertServices_ResolveFromServiceProvider()
    {
        var alertSettings = _serviceProvider.GetRequiredService<AlertSettings>();
        var alertSettingsInterface = _serviceProvider.GetRequiredService<IAlertSettings>();
        var clock = _serviceProvider.GetRequiredService<IClock>();

        Assert.Multiple(() =>
        {
            Assert.That(alertSettings, Is.Not.Null);
            Assert.That(alertSettingsInterface, Is.SameAs(alertSettings));
            Assert.That(clock, Is.Not.Null);
        });
    }

    [Test]
    public async Task GetAlerts_ReturnsActiveAlerts_AndHidesSnoozedAndDismissedByDefault()
    {
        var alertKey = SeedDueTodayFixedExpense();

        var alerts = await AlertTools.GetAlerts(_queryDispatcher);

        Assert.That(alerts, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(alerts[0].AlertKey, Is.EqualTo(alertKey));
            Assert.That(alerts[0].Category, Is.EqualTo(AlertCategory.FixedExpense));
            Assert.That(alerts[0].IsSnoozed, Is.False);
            Assert.That(alerts[0].IsDismissed, Is.False);
        });
    }

    [Test]
    public async Task SnoozeAlert_SuppressesDefaultGetAlerts_SurfacesWithIncludeSnoozed_AndPublishesNotification()
    {
        var alertKey = SeedDueTodayFixedExpense();

        var response = await AlertTools.SnoozeAlert(
            _commandDispatcher,
            _queryDispatcher,
            _mockPublisher,
            alertKey,
            hours: 24);

        Assert.That(response, Does.Not.StartWith("Error:"));
        await _mockPublisher.Received(1).PublishAsync(
            Arg.Any<McpDataChangedNotification>());

        var activeAlerts = await AlertTools.GetAlerts(_queryDispatcher, includeSnoozed: false);
        Assert.That(activeAlerts, Is.Empty);

        var withSnoozed = await AlertTools.GetAlerts(_queryDispatcher, includeSnoozed: true);
        Assert.That(withSnoozed, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(withSnoozed[0].AlertKey, Is.EqualTo(alertKey));
            Assert.That(withSnoozed[0].IsSnoozed, Is.True);
            Assert.That(withSnoozed[0].SnoozedUntil, Is.EqualTo(FixedUtcNow.AddHours(24)));
        });
    }

    [TestCase(0)]
    [TestCase(-5)]
    public async Task SnoozeAlert_InvalidHours_ReturnsError_AndDoesNotSuppressAlert(int hours)
    {
        var alertKey = SeedDueTodayFixedExpense();

        var response = await AlertTools.SnoozeAlert(
            _commandDispatcher,
            _queryDispatcher,
            _mockPublisher,
            alertKey,
            hours: hours);

        Assert.That(response, Does.StartWith("Error:"));
        await _mockPublisher.DidNotReceive().PublishAsync(
            Arg.Any<McpDataChangedNotification>());

        var activeAlerts = await AlertTools.GetAlerts(_queryDispatcher);
        Assert.That(activeAlerts, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task DismissAlert_SuppressesDefaultGetAlerts_SurfacesWithIncludeDismissed_AndPublishesNotification()
    {
        var alertKey = SeedDueTodayFixedExpense();

        var response = await AlertTools.DismissAlert(
            _commandDispatcher,
            _queryDispatcher,
            _mockPublisher,
            alertKey);

        Assert.That(response, Does.Not.StartWith("Error:"));
        await _mockPublisher.Received(1).PublishAsync(
            Arg.Any<McpDataChangedNotification>());

        var activeAlerts = await AlertTools.GetAlerts(_queryDispatcher, includeDismissed: false);
        Assert.That(activeAlerts, Is.Empty);

        var withDismissed = await AlertTools.GetAlerts(_queryDispatcher, includeDismissed: true);
        Assert.That(withDismissed, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(withDismissed[0].AlertKey, Is.EqualTo(alertKey));
            Assert.That(withDismissed[0].IsDismissed, Is.True);
        });
    }

    [Test]
    public async Task SnoozeAlert_And_DismissAlert_UnknownAlertKey_ReturnError()
    {
        const string unknownKey = "FixedExpense:does-not-exist:2026-06";

        var snoozeResponse = await AlertTools.SnoozeAlert(
            _commandDispatcher,
            _queryDispatcher,
            _mockPublisher,
            unknownKey,
            hours: 24);

        var dismissResponse = await AlertTools.DismissAlert(
            _commandDispatcher,
            _queryDispatcher,
            _mockPublisher,
            unknownKey);

        Assert.Multiple(() =>
        {
            Assert.That(snoozeResponse, Does.StartWith("Error:"));
            Assert.That(dismissResponse, Does.StartWith("Error:"));
        });
        await _mockPublisher.DidNotReceive().PublishAsync(
            Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task ResetDismissedAlerts_ResurfacesDismissedAlert_AndPublishesNotification()
    {
        var alertKey = SeedDueTodayFixedExpense();

        var dismissResponse = await AlertTools.DismissAlert(
            _commandDispatcher,
            _queryDispatcher,
            _mockPublisher,
            alertKey);
        Assert.That(dismissResponse, Does.Not.StartWith("Error:"));

        var suppressedAlerts = await AlertTools.GetAlerts(_queryDispatcher);
        Assert.That(suppressedAlerts, Is.Empty);

        _mockPublisher.ClearReceivedCalls();

        var resetResponse = await AlertTools.ResetDismissedAlerts(_commandDispatcher, _mockPublisher);

        Assert.That(resetResponse, Does.Not.StartWith("Error:"));
        await _mockPublisher.Received(1).PublishAsync(
            Arg.Any<McpDataChangedNotification>());

        var resurfacedAlerts = await AlertTools.GetAlerts(_queryDispatcher);
        Assert.That(resurfacedAlerts, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(resurfacedAlerts[0].AlertKey, Is.EqualTo(alertKey));
            Assert.That(resurfacedAlerts[0].IsDismissed, Is.False);
        });
    }

    [Test]
    public async Task ResetDismissedAlerts_WhenNoDismissedAlertsExist_Succeeds_AndPublishesNotification()
    {
        var response = await AlertTools.ResetDismissedAlerts(_commandDispatcher, _mockPublisher);

        Assert.That(response, Does.Not.StartWith("Error:"));
        await _mockPublisher.Received(1).PublishAsync(
            Arg.Any<McpDataChangedNotification>());
    }
}
