using Valt.Core.Common;
using Valt.Core.Kernel;
using Valt.Core.Modules.Goals.Events;

namespace Valt.Core.Modules.Goals;

public sealed class Goal : AggregateRoot<GoalId>
{
    public DateOnly RefDate { get; private set; }
    public GoalPeriods Period { get; private set; }
    public DateOnly? StartDate { get; private set; }
    public IGoalType GoalType { get; private set; }
    public decimal Progress { get; private set; }
    public bool IsUpToDate { get; private set; }
    public DateTime LastUpdatedAt { get; private set; }
    public GoalStates State { get; private set; }
    public bool IsRecurring { get; private set; }
    public GoalId? RecurrenceSeriesId { get; private set; }

    private Goal(GoalId id, DateOnly refDate, GoalPeriods period, DateOnly? startDate, IGoalType goalType, decimal progress,
        bool isUpToDate, DateTime lastUpdatedAt, GoalStates state, int version, bool isRecurring, GoalId? recurrenceSeriesId)
    {
        Id = id;
        RefDate = refDate;
        Period = period;
        StartDate = startDate;
        GoalType = goalType;
        Progress = progress;
        IsUpToDate = isUpToDate;
        LastUpdatedAt = lastUpdatedAt;
        State = state;
        Version = version;
        IsRecurring = isRecurring;
        RecurrenceSeriesId = recurrenceSeriesId;
    }

    public static Goal Create(GoalId id, DateOnly refDate, GoalPeriods period, IGoalType goalType,
        decimal progress, bool isUpToDate, DateTime lastUpdatedAt, GoalStates state, int version)
    {
        return Create(id, refDate, period, null, goalType, progress, isUpToDate, lastUpdatedAt, state, version, false, null);
    }

    public static Goal Create(GoalId id, DateOnly refDate, GoalPeriods period, DateOnly? startDate, IGoalType goalType,
        decimal progress, bool isUpToDate, DateTime lastUpdatedAt, GoalStates state, int version)
    {
        return Create(id, refDate, period, startDate, goalType, progress, isUpToDate, lastUpdatedAt, state, version, false, null);
    }

    public static Goal Create(GoalId id, DateOnly refDate, GoalPeriods period, DateOnly? startDate, IGoalType goalType,
        decimal progress, bool isUpToDate, DateTime lastUpdatedAt, GoalStates state, int version,
        bool isRecurring, GoalId? recurrenceSeriesId = null)
    {
        return new Goal(id, refDate, period, startDate, goalType, progress, isUpToDate, lastUpdatedAt, state, version, isRecurring, recurrenceSeriesId);
    }

    public static Goal New(DateOnly refDate, GoalPeriods period, IGoalType goalType, DateOnly? startDate = null,
        bool isRecurring = false, GoalId? recurrenceSeriesId = null)
    {
        var id = new GoalId();
        var seriesId = isRecurring ? recurrenceSeriesId ?? id : recurrenceSeriesId;
        var goal = new Goal(
            id,
            refDate,
            period,
            startDate,
            goalType,
            0m,
            false,
            DateTime.MinValue,
            GoalStates.Open,
            0,
            isRecurring,
            seriesId);

        goal.AddEvent(new GoalCreatedEvent(goal));
        return goal;
    }

    public void MarkAsStale()
    {
        if (!IsUpToDate)
            return;

        IsUpToDate = false;
        AddEvent(new GoalUpdatedEvent(this));
    }

    public void UpdateProgress(decimal progress, IGoalType updatedGoalType, DateTime updatedAt)
    {
        Progress = progress;
        GoalType = updatedGoalType;
        IsUpToDate = true;
        LastUpdatedAt = updatedAt;

        // Auto-transition based on progression mode
        // ZeroToSuccess: progress goes 0% → 100%, completes at 100%
        // DecreasingSuccess: progress goes 0% → 100% (bad), fails at 100%
        if (State == GoalStates.Open)
        {
            if (updatedGoalType.ProgressionMode == ProgressionMode.ZeroToSuccess && progress >= 100m)
                State = GoalStates.Completed;
            else if (updatedGoalType.ProgressionMode == ProgressionMode.DecreasingSuccess && progress >= 100m)
                State = GoalStates.Failed;
        }

        AddEvent(new GoalUpdatedEvent(this));
    }

    public void Recalculate()
    {
        if (State != GoalStates.Completed && State != GoalStates.Failed)
            return;

        State = GoalStates.Open;
        IsUpToDate = false;
        AddEvent(new GoalUpdatedEvent(this));
    }

    public void SetRecurring(bool isRecurring)
    {
        if (IsRecurring == isRecurring)
            return;

        IsRecurring = isRecurring;
        if (isRecurring)
            RecurrenceSeriesId ??= Id;

        AddEvent(new GoalUpdatedEvent(this));
    }

    public Goal CloneForPeriod(DateOnly nextRefDate)
    {
        DateOnly? nextStartDate = null;
        if (Period == GoalPeriods.Yearly && StartDate.HasValue)
        {
            var yearDelta = nextRefDate.Year - StartDate.Value.Year;
            nextStartDate = yearDelta > 0
                ? StartDate.Value.AddYears(yearDelta)
                : StartDate.Value.AddYears(1);
        }

        return New(
            nextRefDate,
            Period,
            GoalType.ResetCalculated(),
            nextStartDate,
            isRecurring: true,
            recurrenceSeriesId: RecurrenceSeriesId ?? Id);
    }

    public void Edit(DateOnly refDate, GoalPeriods period, IGoalType goalType, DateOnly? startDate = null, bool? isRecurring = null)
    {
        RefDate = refDate;
        Period = period;
        StartDate = startDate;
        GoalType = goalType;
        if (isRecurring.HasValue)
        {
            IsRecurring = isRecurring.Value;
            if (isRecurring.Value)
                RecurrenceSeriesId ??= Id;
        }
        IsUpToDate = false;
        AddEvent(new GoalUpdatedEvent(this));
    }

    public DateOnlyRange GetPeriodRange() => Period switch
    {
        GoalPeriods.Monthly => new DateOnlyRange(
            new DateOnly(RefDate.Year, RefDate.Month, 1),
            new DateOnly(RefDate.Year, RefDate.Month, DateTime.DaysInMonth(RefDate.Year, RefDate.Month))),
        GoalPeriods.Yearly => new DateOnlyRange(
            StartDate ?? new DateOnly(RefDate.Year, 1, 1),
            new DateOnly(RefDate.Year, 12, 31)),
        _ => throw new ArgumentOutOfRangeException()
    };
}
