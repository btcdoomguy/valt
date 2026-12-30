using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NUnit.Framework;
using System.Linq;
using Valt.App;
using Valt.App.Kernel;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Notifications;
using Valt.App.Kernel.Queries;
using Valt.Infra.Mcp.Notifications;
using Valt.App.Modules.Goals.DTOs;
using Valt.App.Modules.Goals.Queries.GetGoal;
using Valt.App.Modules.Goals.Queries.GetGoalContributingTransactions;
using Valt.Core.Common;
using Valt.Core.Modules.Budget.Accounts;
using Valt.Core.Modules.Goals;
using Valt.Core.Modules.Goals.Contracts;
using Valt.Infra.Mcp.Tools;
using Valt.Tests.Builders;

namespace Valt.Tests.Infrastructure.Mcp.Tools;

[TestFixture]
public class GoalToolsTests : IntegrationTest
{
    private IQueryDispatcher _queryDispatcher = null!;
    private ICommandDispatcher _commandDispatcher = null!;
    private IGoalRepository _goalRepository = null!;

    [OneTimeSetUp]
    public void AddApplicationLayer()
    {
        _serviceCollection.AddValtApp();
        RebuildServiceProvider();
    }

    [SetUp]
    public new async Task SetUp()
    {
        _queryDispatcher = _serviceProvider.GetRequiredService<IQueryDispatcher>();
        _commandDispatcher = _serviceProvider.GetRequiredService<ICommandDispatcher>();
        _goalRepository = _serviceProvider.GetRequiredService<IGoalRepository>();

        var existingGoals = (await _goalRepository.GetAllAsync()).ToList();
        foreach (var goal in existingGoals)
            await _goalRepository.DeleteAsync(goal);

        _localDatabase.GetTransactions().DeleteAll();
        _localDatabase.GetAccounts().DeleteAll();
        _localDatabase.GetCategories().DeleteAll();
    }

    [Test]
    public async Task Supported_Parity_With_AppQuery()
    {
        // Arrange: StackBitcoin monthly goal over June 2024, with a fiat account
        // and one Bitcoin income + one Bitcoin expense in a seeded BTC account
        var goal = GoalBuilder.AStackBitcoinGoal(1_000_000)
            .WithRefDate(new DateOnly(2024, 6, 15))
            .WithPeriod(GoalPeriods.Monthly)
            .Build();
        await _goalRepository.SaveAsync(goal);
        var goalId = goal.Id.Value;

        var fiatAccount = FiatAccountBuilder.AnAccount()
            .WithName("Checking")
            .WithFiatCurrency(FiatCurrency.Usd)
            .Build();
        _localDatabase.GetAccounts().Insert(fiatAccount);

        var btcAccount = BtcAccountBuilder.AnAccount()
            .WithName("Savings BTC")
            .Build();
        _localDatabase.GetAccounts().Insert(btcAccount);
        var btcAccountId = new AccountId(btcAccount.Id.ToString());

        _localDatabase.GetTransactions().Insert(TransactionBuilder.ATransaction()
            .WithDate(new DateOnly(2024, 6, 10)).WithName("BTC income")
            .AsBitcoinIncome(btcAccountId, 100_000).Build());
        _localDatabase.GetTransactions().Insert(TransactionBuilder.ATransaction()
            .WithDate(new DateOnly(2024, 6, 15)).WithName("BTC spend")
            .AsBitcoinExpense(btcAccountId, 25_000).Build());

        // Act: through the MCP tool (direct static invocation, DI-resolved dispatcher)
        var mcpResult = await GoalTools.GetGoalContributingTransactions(_queryDispatcher, goalId);

        // Assert: supported, typed, and structurally complete
        Assert.That(mcpResult, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(mcpResult!.Supported, Is.True);
            Assert.That(mcpResult.GoalType, Is.EqualTo("StackBitcoin"));
            Assert.That(mcpResult.StrategyUnit, Is.EqualTo("Sats"));
            Assert.That(mcpResult.Rows, Has.Count.EqualTo(2));
            Assert.That(mcpResult.FinalTotal, Is.EqualTo(mcpResult.Rows[^1].RunningTotal));
        });

        // Semantic expectations for the seeded scenario (pin the values, not just
        // MCP↔App parity — a systematic formula bug on both sides must still fail here):
        // +100,000 sats BTC income on 06-10, then −25,000 sats BTC spend on 06-15.
        Assert.Multiple(() =>
        {
            Assert.That(mcpResult!.Rows[0].Contribution, Is.EqualTo(100_000m));
            Assert.That(mcpResult.Rows[0].RunningTotal, Is.EqualTo(100_000m));
            Assert.That(mcpResult.Rows[1].Contribution, Is.EqualTo(-25_000m));
            Assert.That(mcpResult.Rows[1].RunningTotal, Is.EqualTo(75_000m));
            Assert.That(mcpResult.FinalTotal, Is.EqualTo(75_000m));
        });

        // Parity: dispatch the same App query directly through the container and
        // assert field-by-field — never against a hand-built expectation list
        var appResult = await _queryDispatcher.DispatchAsync(
            new GetGoalContributingTransactionsQuery { GoalId = goalId });
        Assert.That(appResult.IsSuccess, Is.True);
        var appRows = ((GoalContributingTransactionsResult.Supported)appResult.Value!).Rows;

        Assert.That(mcpResult!.Rows, Has.Count.EqualTo(appRows.Count));
        decimal previousRunningTotal = 0m;
        for (var i = 0; i < appRows.Count; i++)
        {
            var mcp = mcpResult.Rows[i];
            var app = appRows[i];
            var expectedContribution = i == 0
                ? app.RunningTotal
                : app.RunningTotal - previousRunningTotal;
            previousRunningTotal = app.RunningTotal;

            Assert.Multiple(() =>
            {
                Assert.That(mcp.Date, Is.EqualTo(app.Date));
                Assert.That(mcp.Description, Is.EqualTo(app.Description));
                Assert.That(mcp.Account, Is.EqualTo(app.AccountName));
                Assert.That(mcp.Category, Is.EqualTo(app.CategoryName));
                Assert.That(mcp.FiatAmount, Is.EqualTo(app.FiatAmount.Value));
                Assert.That(mcp.FiatCurrencyCode, Is.EqualTo(app.FiatCurrencyCode));
                Assert.That(mcp.SatsAmount, Is.EqualTo(app.SatsAmount.Sats));
                Assert.That(mcp.RunningTotal, Is.EqualTo(app.RunningTotal));
                Assert.That(mcp.Contribution, Is.EqualTo(expectedContribution));
            });
        }
    }

    [Test]
    public async Task NetWorthBtc_ReturnsSupportedFalse()
    {
        // Arrange: a goal type whose progress is not derived from transactions
        var goal = GoalBuilder.ANetWorthBtcGoal(10_000_000)
            .WithRefDate(new DateOnly(2024, 6, 15))
            .WithPeriod(GoalPeriods.Monthly)
            .Build();
        await _goalRepository.SaveAsync(goal);

        // Act
        var result = await GoalTools.GetGoalContributingTransactions(_queryDispatcher, goal.Id.Value);

        // Assert: typed not-supported, not an error
        Assert.That(result, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(result!.Supported, Is.False);
            Assert.That(result.GoalType, Is.EqualTo("NetWorthBtc"));
            Assert.That(result.StrategyUnit, Is.Null);
            Assert.That(result.FinalTotal, Is.Null);
            Assert.That(result.Rows, Is.Empty);
        });
    }

    [Test]
    public async Task UnknownGoalId_ReturnsNull()
    {
        var result = await GoalTools.GetGoalContributingTransactions(
            _queryDispatcher, "000000000000000000000099");

        Assert.That(result, Is.Null);
    }

    [Test]
    public async Task QueryFailure_ReturnsTypedErrorInsteadOfNull()
    {
        // Arrange: the goal exists, but the contributing-transactions query fails —
        // the tool must surface a typed error, not the same null used for not-found
        var goalDto = new GoalDTO
        {
            Id = "goal-1",
            RefDate = new DateOnly(2024, 6, 15),
            Period = 0,
            StartDate = null,
            Progress = 0m,
            IsUpToDate = true,
            LastUpdatedAt = DateTime.UtcNow,
            State = 0,
            GoalType = new StackBitcoinGoalTypeOutputDTO { TargetSats = 1_000_000, CalculatedSats = 0 }
        };

        var dispatcher = Substitute.For<IQueryDispatcher>();
        dispatcher.DispatchAsync<GoalDTO?>(Arg.Any<GetGoalQuery>()).Returns(goalDto);
        dispatcher.DispatchAsync<Result<GoalContributingTransactionsResult>>(
                Arg.Any<GetGoalContributingTransactionsQuery>())
            .Returns(Result<GoalContributingTransactionsResult>.Failure("TEST_ERROR", "query exploded"));

        // Act
        var result = await GoalTools.GetGoalContributingTransactions(dispatcher, goalDto.Id);

        // Assert: typed failure, distinguishable from both not-found (null) and NotSupported
        Assert.That(result, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(result!.Supported, Is.False);
            Assert.That(result.Error, Is.EqualTo("query exploded"));
            Assert.That(result.GoalType, Is.EqualTo("StackBitcoin"));
            Assert.That(result.StrategyUnit, Is.Null);
            Assert.That(result.FinalTotal, Is.Null);
            Assert.That(result.Rows, Is.Empty);
        });
    }

    [Test]
    public async Task CreateStackBitcoinGoal_WithIsRecurring_PersistsAndReturnsInGetGoalsAndGetGoal()
    {
        // Arrange
        var publisher = Substitute.For<INotificationPublisher>();

        // Act
        var createResult = await GoalTools.CreateStackBitcoinGoal(
            _commandDispatcher,
            publisher,
            refDate: "2025-02-01",
            period: (int)GoalPeriods.Monthly,
            targetSats: 250_000,
            isRecurring: true);

        // Assert
        Assert.That(createResult, Does.Contain("Stack Bitcoin goal created with ID:"));
        var goalId = createResult.Split("ID: ")[1].Trim();

        var fetchedGoal = await GoalTools.GetGoal(_queryDispatcher, goalId);
        var fetchedGoals = await GoalTools.GetGoals(_queryDispatcher, "2025-02-15");

        Assert.Multiple(() =>
        {
            Assert.That(fetchedGoal, Is.Not.Null);
            Assert.That(fetchedGoal!.IsRecurring, Is.True);
            Assert.That(fetchedGoal.RecurrenceSeriesId, Is.Not.Null.And.Not.Empty);
            Assert.That(fetchedGoals.Any(g => g.Id == goalId && g.IsRecurring), Is.True);
        });

        await publisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task SetGoalRecurrence_TogglesIsRecurring_AndPublishesNotification()
    {
        // Arrange
        var publisher = Substitute.For<INotificationPublisher>();
        var goal = GoalBuilder.AStackBitcoinGoal(500_000)
            .WithRefDate(new DateOnly(2025, 3, 1))
            .WithPeriod(GoalPeriods.Monthly)
            .Build();
        await _goalRepository.SaveAsync(goal);

        // Act - enable
        var enableResult = await GoalTools.SetGoalRecurrence(
            _commandDispatcher, publisher, goal.Id.Value, isRecurring: true);
        var afterEnable = await GoalTools.GetGoal(_queryDispatcher, goal.Id.Value);

        // Act - disable
        var disableResult = await GoalTools.SetGoalRecurrence(
            _commandDispatcher, publisher, goal.Id.Value, isRecurring: false);
        var afterDisable = await GoalTools.GetGoal(_queryDispatcher, goal.Id.Value);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(enableResult, Does.Contain("enabled"));
            Assert.That(afterEnable!.IsRecurring, Is.True);
            Assert.That(disableResult, Does.Contain("disabled"));
            Assert.That(afterDisable!.IsRecurring, Is.False);
        });

        await publisher.Received(2).PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task EditGoal_UpdatesIsRecurring_AndPublishesNotification()
    {
        // Arrange
        var publisher = Substitute.For<INotificationPublisher>();
        var goal = GoalBuilder.ASpendingLimitGoal(1_000m)
            .WithRefDate(new DateOnly(2025, 4, 1))
            .WithPeriod(GoalPeriods.Monthly)
            .Build();
        await _goalRepository.SaveAsync(goal);

        // Act
        var editResult = await GoalTools.EditGoal(
            _commandDispatcher,
            _queryDispatcher,
            publisher,
            goalId: goal.Id.Value,
            refDate: "2025-04-01",
            period: (int)GoalPeriods.Monthly,
            startDate: null,
            isRecurring: true);

        var updated = await GoalTools.GetGoal(_queryDispatcher, goal.Id.Value);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(editResult, Does.Contain("updated successfully"));
            Assert.That(updated, Is.Not.Null);
            Assert.That(updated!.IsRecurring, Is.True);
        });

        await publisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task RecalculateGoal_ValidGoal_MarksStaleAndPublishesNotification()
    {
        // Arrange
        var publisher = Substitute.For<INotificationPublisher>();
        var goal = GoalBuilder.AStackBitcoinGoal(500_000)
            .WithRefDate(new DateOnly(2025, 5, 1))
            .WithPeriod(GoalPeriods.Monthly)
            .Build();
        await _goalRepository.SaveAsync(goal);

        // Act
        var result = await GoalTools.RecalculateGoal(_commandDispatcher, publisher, goal.Id.Value);
        var staleGoals = await GoalTools.GetStaleGoals(_queryDispatcher);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result, Does.Not.StartWith("Error:"));
            Assert.That(result, Does.Contain(goal.Id.Value));
            Assert.That(staleGoals.Any(g => g.Id == goal.Id.Value), Is.True);
        });
        await publisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task RecalculateGoal_EmptyOrUnknownId_ReturnsErrorWithoutPublishing()
    {
        // Arrange
        var publisher = Substitute.For<INotificationPublisher>();

        // Act
        var emptyResult = await GoalTools.RecalculateGoal(_commandDispatcher, publisher, "   ");
        var unknownResult = await GoalTools.RecalculateGoal(_commandDispatcher, publisher, "000000000000000000000000");

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(emptyResult, Is.EqualTo("Error: Goal ID is required"));
            Assert.That(unknownResult, Does.StartWith("Error:"));
        });
        await publisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task GetStaleGoals_ReturnsStaleGoals_WithoutPublishingNotification()
    {
        // Arrange
        var staleGoal = GoalBuilder.AStackBitcoinGoal(100_000)
            .WithRefDate(new DateOnly(2025, 5, 1))
            .WithPeriod(GoalPeriods.Monthly)
            .Build();
        staleGoal.MarkAsStale();
        await _goalRepository.SaveAsync(staleGoal);

        // Act
        var staleGoals = await GoalTools.GetStaleGoals(_queryDispatcher);

        // Assert
        Assert.That(staleGoals.Any(g => g.Id == staleGoal.Id.Value), Is.True);
    }

    [Test]
    public async Task CopyGoalsFromLastMonth_ValidDate_CopiesPriorMonthGoalsAndPublishesNotification()
    {
        // Arrange: non-recurring monthly goal in May 2025
        var publisher = Substitute.For<INotificationPublisher>();
        var mayGoal = GoalBuilder.ASpendingLimitGoal(2_000m)
            .WithRefDate(new DateOnly(2025, 5, 1))
            .WithPeriod(GoalPeriods.Monthly)
            .Build();
        await _goalRepository.SaveAsync(mayGoal);

        // Act: copy into June 2025
        var result = await GoalTools.CopyGoalsFromLastMonth(_commandDispatcher, publisher, "2025-06-15");
        var juneGoals = await GoalTools.GetGoals(_queryDispatcher, "2025-06-15");

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result, Is.EqualTo("Copied 1 goal(s) from last month"));
            Assert.That(juneGoals, Has.Count.EqualTo(1));
        });
        await publisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task CopyGoalsFromLastMonth_InvalidDate_ReturnsErrorWithoutPublishing()
    {
        // Arrange
        var publisher = Substitute.For<INotificationPublisher>();

        // Act
        var result = await GoalTools.CopyGoalsFromLastMonth(_commandDispatcher, publisher, "not-a-date");

        // Assert
        Assert.That(result, Is.EqualTo("Error: Invalid currentDate format (expected yyyy-MM-dd)"));
        await publisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task MaterializeRecurringGoals_ValidDate_MaterializesAndPublishesNotification()
    {
        // Arrange: recurring monthly goal in May 2025
        var publisher = Substitute.For<INotificationPublisher>();
        await GoalTools.CreateStackBitcoinGoal(
            _commandDispatcher,
            Substitute.For<INotificationPublisher>(),
            refDate: "2025-05-01",
            period: (int)GoalPeriods.Monthly,
            targetSats: 150_000,
            isRecurring: true);

        // Act: materialize as of June 15, 2025
        var result = await GoalTools.MaterializeRecurringGoals(_commandDispatcher, publisher, "2025-06-15");
        var juneGoals = await GoalTools.GetGoals(_queryDispatcher, "2025-06-15");

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result, Is.EqualTo("Materialized 1 recurring goal(s)"));
            Assert.That(juneGoals, Has.Count.EqualTo(1));
        });
        await publisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task MaterializeRecurringGoals_InvalidDate_ReturnsErrorWithoutPublishing()
    {
        // Arrange
        var publisher = Substitute.For<INotificationPublisher>();

        // Act
        var result = await GoalTools.MaterializeRecurringGoals(_commandDispatcher, publisher, "invalid-date");

        // Assert
        Assert.That(result, Is.EqualTo("Error: Invalid today format (expected yyyy-MM-dd)"));
        await publisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }
}
