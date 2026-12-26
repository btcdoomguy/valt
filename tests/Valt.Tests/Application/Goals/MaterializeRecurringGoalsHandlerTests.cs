using NSubstitute;
using Valt.App.Kernel.Notifications;
using Valt.App.Modules.Goals.Commands.DeleteGoal;
using Valt.App.Modules.Goals.Commands.MaterializeRecurringGoals;
using Valt.App.Modules.Goals.Contracts;
using Valt.App.Modules.Goals.Notifications;
using Valt.Core.Common;
using Valt.Core.Modules.Goals;
using Valt.Core.Modules.Goals.GoalTypes;
using Valt.Tests.Builders;

namespace Valt.Tests.Application.Goals;

[TestFixture]
public class MaterializeRecurringGoalsHandlerTests : DatabaseTest
{
    private IGoalProgressState _goalProgressState = null!;
    private INotificationPublisher _notificationPublisher = null!;
    private FakeClock _clock = null!;
    private MaterializeRecurringGoalsHandler _handler = null!;

    [SetUp]
    public async Task SetUpHandler()
    {
        var existingGoals = await _goalRepository.GetAllAsync();
        foreach (var goal in existingGoals)
            await _goalRepository.DeleteAsync(goal);

        _goalProgressState = Substitute.For<IGoalProgressState>();
        _notificationPublisher = Substitute.For<INotificationPublisher>();
        _clock = new FakeClock(new DateTime(2026, 4, 15, 10, 0, 0, DateTimeKind.Utc));
        _handler = new MaterializeRecurringGoalsHandler(
            _goalRepository,
            _goalProgressState,
            _notificationPublisher,
            _clock);
    }

    [Test]
    public async Task HandleAsync_WhenMissedMultipleMonths_CreatesOnlyCurrentPeriodGoal_AndMarksStale()
    {
        var janGoalId = new GoalId();
        var janGoal = GoalBuilder.AStackBitcoinGoal(1_000_000)
            .WithId(janGoalId)
            .WithRefDate(new DateOnly(2026, 1, 1))
            .WithPeriod(GoalPeriods.Monthly)
            .WithProgress(85m)
            .WithIsUpToDate(true)
            .WithIsRecurring(true)
            .WithRecurrenceSeriesId(janGoalId)
            .Build();
        await _goalRepository.SaveAsync(janGoal);

        var result = await _handler.HandleAsync(new MaterializeRecurringGoalsCommand());

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value!.MaterializedCount, Is.EqualTo(1));

        var allGoals = (await _goalRepository.GetAllAsync()).ToList();
        Assert.That(allGoals, Has.Count.EqualTo(2));

        var aprilGoal = allGoals.Single(g => g.Id != janGoalId);
        Assert.Multiple(() =>
        {
            Assert.That(aprilGoal.RefDate, Is.EqualTo(new DateOnly(2026, 4, 1)));
            Assert.That(aprilGoal.Progress, Is.EqualTo(0m));
            Assert.That(aprilGoal.IsUpToDate, Is.False);
            Assert.That(aprilGoal.IsRecurring, Is.True);
            Assert.That(aprilGoal.RecurrenceSeriesId, Is.EqualTo(janGoalId));
        });

        _goalProgressState.Received(1).MarkAsStale();
        await _notificationPublisher.Received(1)
            .PublishAsync(Arg.Is<GoalProgressUpdateRequested>(_ => true));
    }

    [Test]
    public async Task HandleAsync_LatestInstanceWins_ClonesFromMostRecentEditedInstance()
    {
        var seriesId = new GoalId();
        var janGoal = GoalBuilder.ASpendingLimitGoal(1000m)
            .WithId(seriesId)
            .WithRefDate(new DateOnly(2026, 1, 1))
            .WithPeriod(GoalPeriods.Monthly)
            .WithIsRecurring(true)
            .WithRecurrenceSeriesId(seriesId)
            .Build();
        var febGoal = GoalBuilder.ASpendingLimitGoal(2500m)
            .WithRefDate(new DateOnly(2026, 2, 1))
            .WithPeriod(GoalPeriods.Monthly)
            .WithIsRecurring(true)
            .WithRecurrenceSeriesId(seriesId)
            .Build();
        await _goalRepository.SaveAsync(janGoal);
        await _goalRepository.SaveAsync(febGoal);

        var result = await _handler.HandleAsync(new MaterializeRecurringGoalsCommand
        {
            Today = new DateOnly(2026, 3, 5)
        });

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value!.MaterializedCount, Is.EqualTo(1));

        var allGoals = await _goalRepository.GetAllAsync();
        var marchGoal = allGoals.Single(g => g.RefDate == new DateOnly(2026, 3, 1));
        var marchType = (SpendingLimitGoalType)marchGoal.GoalType;

        Assert.That(marchType.TargetAmount, Is.EqualTo(2500m));
    }

    [Test]
    public async Task HandleAsync_CalledTwiceInSamePeriod_IsIdempotent()
    {
        var seriesId = new GoalId();
        var janGoal = GoalBuilder.AStackBitcoinGoal(1_000_000)
            .WithId(seriesId)
            .WithRefDate(new DateOnly(2026, 1, 1))
            .WithPeriod(GoalPeriods.Monthly)
            .WithIsRecurring(true)
            .WithRecurrenceSeriesId(seriesId)
            .Build();
        await _goalRepository.SaveAsync(janGoal);

        var first = await _handler.HandleAsync(new MaterializeRecurringGoalsCommand
        {
            Today = new DateOnly(2026, 2, 10)
        });
        var second = await _handler.HandleAsync(new MaterializeRecurringGoalsCommand
        {
            Today = new DateOnly(2026, 2, 20)
        });

        Assert.Multiple(() =>
        {
            Assert.That(first.Value!.MaterializedCount, Is.EqualTo(1));
            Assert.That(second.Value!.MaterializedCount, Is.EqualTo(0));
        });

        var allGoals = (await _goalRepository.GetAllAsync()).ToList();
        Assert.That(allGoals, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task HandleAsync_YearlyGoalWithLeapDayStartDate_ClampsToFeb28()
    {
        var seriesId = new GoalId();
        var leapYearGoal = GoalBuilder.AStackBitcoinGoal(5_000_000)
            .WithId(seriesId)
            .WithRefDate(new DateOnly(2024, 1, 1))
            .WithStartDate(new DateOnly(2024, 2, 29))
            .WithPeriod(GoalPeriods.Yearly)
            .WithIsRecurring(true)
            .WithRecurrenceSeriesId(seriesId)
            .Build();
        await _goalRepository.SaveAsync(leapYearGoal);

        var result = await _handler.HandleAsync(new MaterializeRecurringGoalsCommand
        {
            Today = new DateOnly(2025, 1, 5)
        });

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value!.MaterializedCount, Is.EqualTo(1));

        var allGoals = await _goalRepository.GetAllAsync();
        var goal2025 = allGoals.Single(g => g.RefDate.Year == 2025);

        Assert.Multiple(() =>
        {
            Assert.That(goal2025.RefDate, Is.EqualTo(new DateOnly(2025, 1, 1)));
            Assert.That(goal2025.StartDate, Is.EqualTo(new DateOnly(2025, 2, 28)));
        });
    }

    [Test]
    public async Task HandleAsync_AfterDeletingMaterializedGoal_DoesNotRecreateIt()
    {
        var seriesId = new GoalId();
        var janGoal = GoalBuilder.AStackBitcoinGoal(1_000_000)
            .WithId(seriesId)
            .WithRefDate(new DateOnly(2026, 1, 1))
            .WithPeriod(GoalPeriods.Monthly)
            .WithIsRecurring(true)
            .WithRecurrenceSeriesId(seriesId)
            .Build();
        await _goalRepository.SaveAsync(janGoal);

        await _handler.HandleAsync(new MaterializeRecurringGoalsCommand
        {
            Today = new DateOnly(2026, 2, 1)
        });

        var allGoals = await _goalRepository.GetAllAsync();
        var febGoal = allGoals.Single(g => g.RefDate == new DateOnly(2026, 2, 1));

        var deleteHandler = new DeleteGoalHandler(_goalRepository);
        var deleteResult = await deleteHandler.HandleAsync(new DeleteGoalCommand { GoalId = febGoal.Id.Value });
        Assert.That(deleteResult.IsSuccess, Is.True);

        var rerunResult = await _handler.HandleAsync(new MaterializeRecurringGoalsCommand
        {
            Today = new DateOnly(2026, 2, 15)
        });

        Assert.That(rerunResult.Value!.MaterializedCount, Is.EqualTo(0));

        var remainingGoals = (await _goalRepository.GetAllAsync()).ToList();
        Assert.That(remainingGoals, Has.Count.EqualTo(1));
        Assert.That(remainingGoals[0].Id, Is.EqualTo(seriesId));
    }
}
