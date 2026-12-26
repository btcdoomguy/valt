using Valt.App.Modules.Goals.Commands.SetGoalRecurrence;
using Valt.Tests.Builders;

namespace Valt.Tests.Application.Goals;

[TestFixture]
public class SetGoalRecurrenceHandlerTests : DatabaseTest
{
    private SetGoalRecurrenceHandler _handler = null!;

    [SetUp]
    public async Task SetUpHandler()
    {
        var existingGoals = await _goalRepository.GetAllAsync();
        foreach (var goal in existingGoals)
            await _goalRepository.DeleteAsync(goal);

        _handler = new SetGoalRecurrenceHandler(_goalRepository);
    }

    [Test]
    public async Task HandleAsync_EnablesRecurrenceAndSetsSeriesId()
    {
        var goal = GoalBuilder.AStackBitcoinGoal(1_000_000)
            .WithIsRecurring(false)
            .Build();
        await _goalRepository.SaveAsync(goal);

        var result = await _handler.HandleAsync(new SetGoalRecurrenceCommand
        {
            GoalId = goal.Id.Value,
            IsRecurring = true
        });

        Assert.That(result.IsSuccess, Is.True);

        var loaded = await _goalRepository.GetByIdAsync(goal.Id);
        Assert.That(loaded, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(loaded!.IsRecurring, Is.True);
            Assert.That(loaded.RecurrenceSeriesId, Is.EqualTo(goal.Id));
        });

        var dto = await _goalQueries.GetGoalAsync(goal.Id.Value);
        Assert.That(dto, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(dto!.IsRecurring, Is.True);
            Assert.That(dto.RecurrenceSeriesId, Is.EqualTo(goal.Id.Value));
        });
    }

    [Test]
    public async Task HandleAsync_DisablesRecurrence_PreservingSeriesId()
    {
        var goalId = new Valt.Core.Modules.Goals.GoalId();
        var goal = GoalBuilder.AStackBitcoinGoal(1_000_000)
            .WithId(goalId)
            .WithIsRecurring(true)
            .WithRecurrenceSeriesId(goalId)
            .Build();
        await _goalRepository.SaveAsync(goal);

        var result = await _handler.HandleAsync(new SetGoalRecurrenceCommand
        {
            GoalId = goal.Id.Value,
            IsRecurring = false
        });

        Assert.That(result.IsSuccess, Is.True);

        var loaded = await _goalRepository.GetByIdAsync(goal.Id);
        Assert.That(loaded, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(loaded!.IsRecurring, Is.False);
            Assert.That(loaded.RecurrenceSeriesId, Is.EqualTo(goal.Id));
        });
    }

    [Test]
    public async Task HandleAsync_WithEmptyGoalId_ReturnsValidationError()
    {
        var result = await _handler.HandleAsync(new SetGoalRecurrenceCommand
        {
            GoalId = "",
            IsRecurring = true
        });

        Assert.Multiple(() =>
        {
            Assert.That(result.IsFailure, Is.True);
            Assert.That(result.Error!.Code, Is.EqualTo("VALIDATION_FAILED"));
        });
    }

    [Test]
    public async Task HandleAsync_WithNonExistentGoalId_ReturnsNotFound()
    {
        var result = await _handler.HandleAsync(new SetGoalRecurrenceCommand
        {
            GoalId = "000000000000000000000001",
            IsRecurring = true
        });

        Assert.Multiple(() =>
        {
            Assert.That(result.IsFailure, Is.True);
            Assert.That(result.Error!.Code, Is.EqualTo("GOAL_NOT_FOUND"));
        });
    }
}
