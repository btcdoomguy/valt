using LiteDB;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NUnit.Framework;
using Valt.App;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Notifications;
using Valt.App.Kernel.Queries;
using Valt.Core.Common;
using Valt.Core.Modules.Budget.FixedExpenses;
using Valt.Infra.Mcp.Notifications;
using Valt.Infra.Mcp.Tools.Budget;
using Valt.Tests.Builders;

namespace Valt.Tests.Mcp;

[TestFixture]
public class FixedExpenseToolsTests : IntegrationTest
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

        _localDatabase.GetFixedExpenses().DeleteAll();
        _localDatabase.GetFixedExpenseRecords().DeleteAll();
        _localDatabase.GetCategories().DeleteAll();
        _localDatabase.GetAccounts().DeleteAll();
        _localDatabase.GetTransactions().DeleteAll();
    }

    private string SeedFixedExpense(
        string name = "Rent",
        decimal amount = 1500m,
        int day = 15,
        bool enabled = true)
    {
        var category = CategoryBuilder.ACategory()
            .WithName($"Cat-{name}")
            .Build();
        _localDatabase.GetCategories().Insert(category);

        var fixedExpense = FixedExpenseBuilder.AFixedExpenseWithCurrency(FiatCurrency.Usd)
            .WithName(name)
            .WithCategoryId(new(category.Id.ToString()))
            .WithFixedAmountRange(amount, FixedExpensePeriods.Monthly, new DateOnly(2026, 6, 1), day)
            .WithEnabled(enabled)
            .Build();
        _localDatabase.GetFixedExpenses().Insert(fixedExpense);

        return fixedExpense.Id.ToString();
    }

    [Test]
    public async Task GetFixedExpensesOfMonth_AcceptsYearMonthAndFullDate_AndDoesNotPublishNotification()
    {
        var id = SeedFixedExpense("Rent", 1500m, 15);

        var byYearMonth = await FixedExpenseTools.GetFixedExpensesOfMonth(_queryDispatcher, "2026-06");
        var byFullDate = await FixedExpenseTools.GetFixedExpensesOfMonth(_queryDispatcher, "2026-06-01");

        Assert.Multiple(() =>
        {
            Assert.That(byYearMonth, Has.Count.EqualTo(1));
            Assert.That(byYearMonth[0].Id, Is.EqualTo(id));
            Assert.That(byYearMonth[0].Name, Is.EqualTo("Rent"));
            Assert.That(byYearMonth[0].ReferenceDate, Is.EqualTo(new DateOnly(2026, 6, 15)));
            Assert.That(byFullDate, Has.Count.EqualTo(1));
            Assert.That(byFullDate[0].Id, Is.EqualTo(id));
        });

        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task GetFixedExpensesOfMonth_InvalidDate_ReturnsEmptyList()
    {
        SeedFixedExpense("Rent", 1500m, 15);

        var result = await FixedExpenseTools.GetFixedExpensesOfMonth(_queryDispatcher, "not-a-date");

        Assert.That(result, Is.Empty);
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task GetFixedExpenseHistory_ExistingId_ReturnsHistory_AndInvalidOrMissingReturnsNull()
    {
        var id = SeedFixedExpense("Internet", 60m, 10);

        var history = await FixedExpenseTools.GetFixedExpenseHistory(_queryDispatcher, id);
        var missing = await FixedExpenseTools.GetFixedExpenseHistory(_queryDispatcher, ObjectId.NewObjectId().ToString());
        var invalid = await FixedExpenseTools.GetFixedExpenseHistory(_queryDispatcher, "bad-id");

        Assert.Multiple(() =>
        {
            Assert.That(history, Is.Not.Null);
            Assert.That(history!.FixedExpenseId, Is.EqualTo(id));
            Assert.That(history.FixedExpenseName, Is.EqualTo("Internet"));
            Assert.That(history.PriceHistory, Has.Count.EqualTo(1));
            Assert.That(missing, Is.Null);
            Assert.That(invalid, Is.Null);
        });

        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task GetFixedExpenseNames_ReturnsEnabled_AndIncludesDisabledWhenCurrentIdProvided()
    {
        var enabledId = SeedFixedExpense("Rent", enabled: true);
        var disabledId = SeedFixedExpense("Old Gym", enabled: false);

        var defaultNames = await FixedExpenseTools.GetFixedExpenseNames(_queryDispatcher);
        var withCurrent = await FixedExpenseTools.GetFixedExpenseNames(_queryDispatcher, disabledId);

        Assert.Multiple(() =>
        {
            Assert.That(defaultNames.Items.Select(x => x.Id), Contains.Item(enabledId));
            Assert.That(defaultNames.Items.Select(x => x.Id), Does.Not.Contain(disabledId));
            Assert.That(withCurrent.Items.Select(x => x.Id), Contains.Item(enabledId));
            Assert.That(withCurrent.Items.Select(x => x.Id), Contains.Item(disabledId));
        });

        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task MarkAndUnmarkFixedExpenseAsPaid_UpdatesMonthState_AndPublishesNotification()
    {
        var id = SeedFixedExpense("Rent", 1500m, 15);

        var markResponse = await FixedExpenseTools.MarkFixedExpenseAsPaid(
            _commandDispatcher,
            _queryDispatcher,
            _mockPublisher,
            id,
            "2026-06-15");

        Assert.That(markResponse, Does.Not.StartWith("Error:"));
        await _mockPublisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());

        var afterMark = await FixedExpenseTools.GetFixedExpensesOfMonth(_queryDispatcher, "2026-06");
        Assert.That(afterMark[0].MarkedAsPaid, Is.True);

        _mockPublisher.ClearReceivedCalls();

        var unmarkResponse = await FixedExpenseTools.UnmarkFixedExpenseAsPaid(
            _commandDispatcher,
            _queryDispatcher,
            _mockPublisher,
            id,
            "2026-06-15");

        Assert.That(unmarkResponse, Does.Not.StartWith("Error:"));
        await _mockPublisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());

        var afterUnmark = await FixedExpenseTools.GetFixedExpensesOfMonth(_queryDispatcher, "2026-06");
        Assert.That(afterUnmark[0].Empty, Is.True);
    }

    [Test]
    public async Task IgnoreAndUndoIgnoreFixedExpense_UpdatesMonthState_AndPublishesNotification()
    {
        var id = SeedFixedExpense("Rent", 1500m, 15);

        var ignoreResponse = await FixedExpenseTools.IgnoreFixedExpense(
            _commandDispatcher,
            _queryDispatcher,
            _mockPublisher,
            id,
            "2026-06-15");

        Assert.That(ignoreResponse, Does.Not.StartWith("Error:"));
        await _mockPublisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());

        var afterIgnore = await FixedExpenseTools.GetFixedExpensesOfMonth(_queryDispatcher, "2026-06");
        Assert.That(afterIgnore[0].Ignored, Is.True);

        _mockPublisher.ClearReceivedCalls();

        var undoResponse = await FixedExpenseTools.UndoIgnoreFixedExpense(
            _commandDispatcher,
            _queryDispatcher,
            _mockPublisher,
            id,
            "2026-06-15");

        Assert.That(undoResponse, Does.Not.StartWith("Error:"));
        await _mockPublisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());

        var afterUndo = await FixedExpenseTools.GetFixedExpensesOfMonth(_queryDispatcher, "2026-06");
        Assert.That(afterUndo[0].Empty, Is.True);
    }

    [Test]
    public async Task StateMutations_NonExistentOrInvalidIdOrBadDate_ReturnError_DoNotPublish_AndDoNotInsertOrphans()
    {
        var existingId = SeedFixedExpense("Rent", 1500m, 15);
        var missingId = ObjectId.NewObjectId().ToString();

        var responses = new[]
        {
            await FixedExpenseTools.MarkFixedExpenseAsPaid(_commandDispatcher, _queryDispatcher, _mockPublisher, missingId, "2026-06-15"),
            await FixedExpenseTools.UnmarkFixedExpenseAsPaid(_commandDispatcher, _queryDispatcher, _mockPublisher, missingId, "2026-06-15"),
            await FixedExpenseTools.IgnoreFixedExpense(_commandDispatcher, _queryDispatcher, _mockPublisher, missingId, "2026-06-15"),
            await FixedExpenseTools.UndoIgnoreFixedExpense(_commandDispatcher, _queryDispatcher, _mockPublisher, missingId, "2026-06-15"),
            await FixedExpenseTools.MarkFixedExpenseAsPaid(_commandDispatcher, _queryDispatcher, _mockPublisher, "bad-id", "2026-06-15"),
            await FixedExpenseTools.IgnoreFixedExpense(_commandDispatcher, _queryDispatcher, _mockPublisher, existingId, "bad-date"),
            await FixedExpenseTools.UnmarkFixedExpenseAsPaid(_commandDispatcher, _queryDispatcher, _mockPublisher, existingId, "bad-date"),
            await FixedExpenseTools.UndoIgnoreFixedExpense(_commandDispatcher, _queryDispatcher, _mockPublisher, existingId, "bad-date")
        };

        Assert.Multiple(() =>
        {
            foreach (var response in responses)
            {
                Assert.That(response, Does.StartWith("Error:"));
            }

            Assert.That(_localDatabase.GetFixedExpenseRecords().Count(), Is.EqualTo(0));
        });

        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }
}
