using Valt.Core.Common;
using Valt.Core.Modules.Goals;
using Valt.Core.Modules.Goals.GoalTypes;

namespace Valt.Tests.Builders;

/// <summary>
/// Builder for creating Goal instances for testing.
/// </summary>

public class GoalBuilder
{
    private GoalId _id = new();
    private DateOnly _refDate = new DateOnly(2024, 1, 15);
    private GoalPeriods _period = GoalPeriods.Monthly;
    private DateOnly? _startDate = null;
    private IGoalType _goalType = new StackBitcoinGoalType(BtcValue.ParseSats(1_000_000));
    private decimal _progress = 0m;
    private bool _isUpToDate = false;
    private DateTime _lastUpdatedAt = DateTime.MinValue;
    private GoalStates _state = GoalStates.Open;
    private int _version = 1;
    private bool _isRecurring = false;
    private GoalId? _recurrenceSeriesId = null;

    public GoalBuilder WithId(GoalId id)
    {
        _id = id;
        return this;
    }

    public GoalBuilder WithRefDate(DateOnly refDate)
    {
        _refDate = refDate;
        return this;
    }

    public GoalBuilder WithPeriod(GoalPeriods period)
    {
        _period = period;
        return this;
    }

    public GoalBuilder WithStartDate(DateOnly? startDate)
    {
        _startDate = startDate;
        return this;
    }

    public GoalBuilder WithGoalType(IGoalType goalType)
    {
        _goalType = goalType;
        return this;
    }

    public GoalBuilder WithProgress(decimal progress)
    {
        _progress = progress;
        return this;
    }

    public GoalBuilder WithIsUpToDate(bool isUpToDate)
    {
        _isUpToDate = isUpToDate;
        return this;
    }

    public GoalBuilder WithLastUpdatedAt(DateTime lastUpdatedAt)
    {
        _lastUpdatedAt = lastUpdatedAt;
        return this;
    }

    public GoalBuilder WithState(GoalStates state)
    {
        _state = state;
        return this;
    }

    public GoalBuilder WithVersion(int version)
    {
        _version = version;
        return this;
    }

    public GoalBuilder WithIsRecurring(bool isRecurring)
    {
        _isRecurring = isRecurring;
        return this;
    }

    public GoalBuilder WithRecurrenceSeriesId(GoalId? seriesId)
    {
        _recurrenceSeriesId = seriesId;
        return this;
    }

    public Goal Build()
    {
        return Goal.Create(_id, _refDate, _period, _startDate, _goalType, _progress, _isUpToDate, _lastUpdatedAt, _state, _version, _isRecurring, _recurrenceSeriesId);
    }

    public static GoalBuilder AGoal() => new();

    public static GoalBuilder AStackBitcoinGoal(long targetSats = 1_000_000) =>
        new GoalBuilder()
            .WithGoalType(new StackBitcoinGoalType(BtcValue.ParseSats(targetSats)));

    public static GoalBuilder AMonthlyGoal() =>
        new GoalBuilder()
            .WithPeriod(GoalPeriods.Monthly);

    public static GoalBuilder AYearlyGoal() =>
        new GoalBuilder()
            .WithPeriod(GoalPeriods.Yearly);

    public static GoalBuilder ASpendingLimitGoal(decimal targetAmount = 1000m) =>
        new GoalBuilder()
            .WithGoalType(new SpendingLimitGoalType(targetAmount));

    public static GoalBuilder ABitcoinHodlGoal(long maxSellableSats = 0) =>
        new GoalBuilder()
            .WithGoalType(new BitcoinHodlGoalType(maxSellableSats));

    public static GoalBuilder AReduceExpenseCategoryGoal(decimal targetAmount = 500m, string categoryId = "cat-1", string categoryName = "Test Category") =>
        new GoalBuilder()
            .WithGoalType(new ReduceExpenseCategoryGoalType(targetAmount, categoryId, categoryName));

    public static GoalBuilder ASaveFiatGoal(decimal targetAmount = 1000m) =>
        new GoalBuilder()
            .WithGoalType(new SaveFiatGoalType(targetAmount));

    public static GoalBuilder ASavingsRateGoal(decimal targetPercentage = 20m) =>
        new GoalBuilder()
            .WithGoalType(new SavingsRateGoalType(targetPercentage));

    public static GoalBuilder ANetWorthBtcGoal(long targetSats = 10_000_000) =>
        new GoalBuilder()
            .WithGoalType(new NetWorthBtcGoalType(targetSats));
}
