using Valt.App.Kernel;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Notifications;
using Valt.App.Modules.Goals.Contracts;
using Valt.App.Modules.Goals.Notifications;
using Valt.Core.Kernel.Abstractions.Time;
using Valt.Core.Modules.Goals;
using Valt.Core.Modules.Goals.Contracts;

namespace Valt.App.Modules.Goals.Commands.MaterializeRecurringGoals;

internal sealed class MaterializeRecurringGoalsHandler : ICommandHandler<MaterializeRecurringGoalsCommand, MaterializeRecurringGoalsResult>
{
    private readonly IGoalRepository _goalRepository;
    private readonly IGoalProgressState _goalProgressState;
    private readonly INotificationPublisher _notificationPublisher;
    private readonly IClock _clock;

    public MaterializeRecurringGoalsHandler(
        IGoalRepository goalRepository,
        IGoalProgressState goalProgressState,
        INotificationPublisher notificationPublisher,
        IClock clock)
    {
        _goalRepository = goalRepository;
        _goalProgressState = goalProgressState;
        _notificationPublisher = notificationPublisher;
        _clock = clock;
    }

    public async Task<Result<MaterializeRecurringGoalsResult>> HandleAsync(
        MaterializeRecurringGoalsCommand command,
        CancellationToken ct = default)
    {
        var today = command.Today ?? _clock.GetCurrentLocalDate();
        var allGoals = await _goalRepository.GetAllAsync();

        var seriesGroups = allGoals.GroupBy(g => g.RecurrenceSeriesId ?? g.Id);
        var materializedCount = 0;

        foreach (var series in seriesGroups)
        {
            var latest = series.OrderByDescending(g => g.RefDate).First();
            if (!latest.IsRecurring)
                continue;

            var currentPeriodRefDate = NormalizeRefDate(today, latest.Period);
            var normalizedLatestRefDate = NormalizeRefDate(latest.RefDate, latest.Period);

            if (currentPeriodRefDate <= normalizedLatestRefDate)
                continue;

            var alreadyExists = series.Any(g =>
                g.Period == latest.Period &&
                NormalizeRefDate(g.RefDate, g.Period) == currentPeriodRefDate);

            if (alreadyExists)
                continue;

            var cloned = latest.CloneForPeriod(currentPeriodRefDate);
            await _goalRepository.SaveAsync(cloned);
            materializedCount++;
        }

        if (materializedCount > 0)
        {
            _goalProgressState.MarkAsStale();
            await _notificationPublisher.PublishAsync(new GoalProgressUpdateRequested());
        }

        return Result<MaterializeRecurringGoalsResult>.Success(
            new MaterializeRecurringGoalsResult(materializedCount));
    }

    private static DateOnly NormalizeRefDate(DateOnly date, GoalPeriods period) => period switch
    {
        GoalPeriods.Monthly => new DateOnly(date.Year, date.Month, 1),
        GoalPeriods.Yearly => new DateOnly(date.Year, 1, 1),
        _ => throw new ArgumentOutOfRangeException(nameof(period))
    };
}
