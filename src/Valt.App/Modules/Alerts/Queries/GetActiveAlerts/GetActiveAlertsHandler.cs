using Valt.App.Kernel.Queries;
using Valt.App.Modules.Alerts.Contracts;
using Valt.App.Modules.Alerts.DTOs;
using Valt.App.Modules.Assets.Contracts;
using Valt.App.Modules.Assets.DTOs;
using Valt.App.Modules.Budget.FixedExpenses.Contracts;
using Valt.App.Modules.Budget.FixedExpenses.Queries.GetFixedExpensesOfMonth;
using Valt.App.Modules.Goals.Contracts;
using Valt.App.Modules.Goals.DTOs;
using Valt.Core.Kernel.Abstractions.Time;
using Valt.Core.Modules.Assets;
using Valt.Core.Modules.Goals;

namespace Valt.App.Modules.Alerts.Queries.GetActiveAlerts;

internal sealed class GetActiveAlertsHandler : IQueryHandler<GetActiveAlertsQuery, IReadOnlyList<AlertDTO>>
{
    private readonly IAssetQueries _assetQueries;
    private readonly IFixedExpenseQueries _fixedExpenseQueries;
    private readonly IGoalQueries _goalQueries;
    private readonly IAlertAcknowledgementQueries _acknowledgementQueries;
    private readonly IAlertSettings _settings;
    private readonly IClock _clock;

    public GetActiveAlertsHandler(
        IAssetQueries assetQueries,
        IFixedExpenseQueries fixedExpenseQueries,
        IGoalQueries goalQueries,
        IAlertAcknowledgementQueries acknowledgementQueries,
        IAlertSettings settings,
        IClock clock)
    {
        _assetQueries = assetQueries;
        _fixedExpenseQueries = fixedExpenseQueries;
        _goalQueries = goalQueries;
        _acknowledgementQueries = acknowledgementQueries;
        _settings = settings;
        _clock = clock;
    }

    public async Task<IReadOnlyList<AlertDTO>> HandleAsync(
        GetActiveAlertsQuery query,
        CancellationToken ct = default)
    {
        var today = _clock.GetCurrentLocalDate();
        var utcNow = _clock.GetCurrentDateTimeUtc();

        var candidates = new List<AlertDTO>();

        if (_settings.EnableLoanAlerts || _settings.EnableLeverageAlerts || _settings.EnableLiquidityPoolAlerts)
        {
            var assets = await _assetQueries.GetAllAsync();

            if (_settings.EnableLoanAlerts)
                EvaluateBtcLoans(assets, today, candidates);

            if (_settings.EnableLeverageAlerts)
                EvaluateLeveragedPositions(assets, candidates);

            if (_settings.EnableLiquidityPoolAlerts)
                EvaluateLiquidityPools(assets, candidates);
        }

        if (_settings.EnableFixedExpenseAlerts)
        {
            var expenses = await _fixedExpenseQueries.GetFixedExpensesOfMonthAsync(today);
            EvaluateFixedExpenses(expenses, today, candidates);
        }

        if (_settings.EnableGoalAlerts)
        {
            var goals = await _goalQueries.GetGoalsAsync(today);
            EvaluateDecreasingGoals(goals, candidates);
        }

        var acknowledgements = await _acknowledgementQueries.GetAllAsync();
        var acksByKey = acknowledgements.ToDictionary(a => a.AlertKey, StringComparer.Ordinal);

        var results = new List<AlertDTO>(candidates.Count);
        foreach (var candidate in candidates)
        {
            if (TryApplyAcknowledgement(candidate, acksByKey, utcNow, query, out var resolved))
                results.Add(resolved);
        }

        return results
            .OrderByDescending(a => a.Severity)
            .ThenBy(a => a.Category)
            .ThenBy(a => a.Title, StringComparer.Ordinal)
            .ToList();
    }

    private void EvaluateBtcLoans(
        IReadOnlyList<AssetDTO> assets,
        DateOnly today,
        List<AlertDTO> candidates)
    {
        foreach (var asset in assets)
        {
            if (asset.AssetTypeId != (int)AssetTypes.BtcLoan || asset.LoanStatusId != (int)LoanStatus.Active)
                continue;

            if (asset.LoanHealthStatusId == (int)LoanHealthStatus.Danger)
            {
                candidates.Add(new AlertDTO
                {
                    AlertKey = $"LoanLtv:{asset.Id}",
                    Fingerprint = "LoanLtv:Danger",
                    Category = AlertCategory.BtcLoan,
                    Severity = AlertSeverity.Critical,
                    Title = $"{asset.Name} LTV Danger",
                    Message = asset.CurrentLtv.HasValue
                        ? $"BTC Loan '{asset.Name}' LTV is at {asset.CurrentLtv.Value:F1}% (Danger)"
                        : $"BTC Loan '{asset.Name}' LTV is in Danger zone",
                    SafeModeMessage = $"BTC Loan '{asset.Name}' LTV is in Danger zone",
                    TargetTab = "Assets",
                    TargetEntityId = asset.Id,
                    Kind = AlertKind.LoanLtvDanger,
                    SubjectName = asset.Name,
                    MetricValue = asset.CurrentLtv
                });
            }
            else if (asset.LoanHealthStatusId == (int)LoanHealthStatus.Warning)
            {
                candidates.Add(new AlertDTO
                {
                    AlertKey = $"LoanLtv:{asset.Id}",
                    Fingerprint = "LoanLtv:Warning",
                    Category = AlertCategory.BtcLoan,
                    Severity = AlertSeverity.Warning,
                    Title = $"{asset.Name} LTV Warning",
                    Message = asset.CurrentLtv.HasValue
                        ? $"BTC Loan '{asset.Name}' LTV is at {asset.CurrentLtv.Value:F1}% (Warning)"
                        : $"BTC Loan '{asset.Name}' LTV is in Warning zone",
                    SafeModeMessage = $"BTC Loan '{asset.Name}' LTV is in Warning zone",
                    TargetTab = "Assets",
                    TargetEntityId = asset.Id,
                    Kind = AlertKind.LoanLtvWarning,
                    SubjectName = asset.Name,
                    MetricValue = asset.CurrentLtv
                });
            }

            if (asset.RepaymentDate.HasValue)
            {
                var daysUntil = asset.RepaymentDate.Value.DayNumber - today.DayNumber;
                var clampedDays = Math.Max(0, daysUntil);
                if (clampedDays <= _settings.LoanRepaymentLeadDays)
                {
                    var isOverdue = asset.RepaymentDate.Value < today;
                    candidates.Add(new AlertDTO
                    {
                        AlertKey = $"LoanRepayment:{asset.Id}",
                        Fingerprint = isOverdue ? "LoanRepayment:Overdue" : "LoanRepayment:DueSoon",
                        Category = AlertCategory.BtcLoan,
                        Severity = AlertSeverity.Warning,
                        Title = isOverdue ? $"{asset.Name} Repayment Overdue" : $"{asset.Name} Repayment Due Soon",
                        Message = isOverdue
                            ? $"BTC Loan '{asset.Name}' repayment was due on {asset.RepaymentDate.Value:yyyy-MM-dd}"
                            : $"BTC Loan '{asset.Name}' repayment is due in {clampedDays} day(s)",
                        SafeModeMessage = isOverdue
                            ? $"BTC Loan '{asset.Name}' repayment is overdue"
                            : $"BTC Loan '{asset.Name}' repayment is due soon",
                        TargetTab = "Assets",
                        TargetEntityId = asset.Id,
                        Kind = isOverdue ? AlertKind.LoanRepaymentOverdue : AlertKind.LoanRepaymentDueSoon,
                        SubjectName = asset.Name,
                        ReferenceDate = asset.RepaymentDate,
                        DaysCount = clampedDays
                    });
                }
            }
        }
    }

    private static void EvaluateLeveragedPositions(
        IReadOnlyList<AssetDTO> assets,
        List<AlertDTO> candidates)
    {
        foreach (var asset in assets)
        {
            if (asset.AssetTypeId != (int)AssetTypes.LeveragedPosition || asset.IsAtRisk != true)
                continue;

            candidates.Add(new AlertDTO
            {
                AlertKey = $"LeverageRisk:{asset.Id}",
                Fingerprint = "LeverageRisk:AtRisk",
                Category = AlertCategory.LeveragedPosition,
                Severity = AlertSeverity.Critical,
                Title = $"{asset.Name} Liquidation Risk",
                Message = asset.DistanceToLiquidation.HasValue
                    ? $"Leveraged position '{asset.Name}' is at risk ({asset.DistanceToLiquidation.Value:F1}% to liquidation)"
                    : $"Leveraged position '{asset.Name}' is at risk of liquidation",
                SafeModeMessage = $"Leveraged position '{asset.Name}' is at risk of liquidation",
                TargetTab = "Assets",
                TargetEntityId = asset.Id,
                Kind = AlertKind.LeveragedPositionAtRisk,
                SubjectName = asset.Name,
                MetricValue = asset.DistanceToLiquidation
            });
        }
    }

    private static void EvaluateLiquidityPools(
        IReadOnlyList<AssetDTO> assets,
        List<AlertDTO> candidates)
    {
        foreach (var asset in assets)
        {
            if (asset.AssetTypeId != (int)AssetTypes.LiquidityPool)
                continue;

            if (asset.RangeStatusId == (int)LiquidityPoolRangeStatus.BelowRange)
            {
                candidates.Add(new AlertDTO
                {
                    AlertKey = $"LiquidityPoolRange:{asset.Id}",
                    Fingerprint = "LiquidityPool:BelowRange",
                    Category = AlertCategory.LiquidityPool,
                    Severity = AlertSeverity.Warning,
                    Title = $"{asset.Name} Below Range",
                    Message = $"Liquidity pool '{asset.Name}' is below range",
                    SafeModeMessage = $"Liquidity pool '{asset.Name}' is below range",
                    TargetTab = "Assets",
                    TargetEntityId = asset.Id,
                    Kind = AlertKind.LiquidityPoolBelowRange,
                    SubjectName = asset.Name
                });
            }
            else if (asset.RangeStatusId == (int)LiquidityPoolRangeStatus.AboveRange)
            {
                candidates.Add(new AlertDTO
                {
                    AlertKey = $"LiquidityPoolRange:{asset.Id}",
                    Fingerprint = "LiquidityPool:AboveRange",
                    Category = AlertCategory.LiquidityPool,
                    Severity = AlertSeverity.Warning,
                    Title = $"{asset.Name} Above Range",
                    Message = $"Liquidity pool '{asset.Name}' is above range",
                    SafeModeMessage = $"Liquidity pool '{asset.Name}' is above range",
                    TargetTab = "Assets",
                    TargetEntityId = asset.Id,
                    Kind = AlertKind.LiquidityPoolAboveRange,
                    SubjectName = asset.Name
                });
            }
        }
    }

    private static void EvaluateFixedExpenses(
        IReadOnlyList<FixedExpenseEntryDTO> expenses,
        DateOnly today,
        List<AlertDTO> candidates)
    {
        foreach (var entry in expenses)
        {
            if (!entry.Empty)
                continue;

            if (entry.ReferenceDate.Year != today.Year || entry.ReferenceDate.Month != today.Month)
                continue;

            if (entry.ReferenceDate < today)
            {
                candidates.Add(new AlertDTO
                {
                    AlertKey = $"FixedExpense:{entry.Id}:{today:yyyy-MM}",
                    Fingerprint = "Expense:Overdue",
                    Category = AlertCategory.FixedExpense,
                    Severity = AlertSeverity.Warning,
                    Title = $"{entry.Name} Overdue",
                    Message = $"Fixed expense '{entry.Name}' was due on {entry.ReferenceDate:yyyy-MM-dd}",
                    SafeModeMessage = $"Fixed expense '{entry.Name}' is overdue",
                    TargetTab = "Transactions",
                    TargetEntityId = entry.Id,
                    Kind = AlertKind.FixedExpenseOverdue,
                    SubjectName = entry.Name,
                    ReferenceDate = entry.ReferenceDate
                });
            }
            else if (entry.ReferenceDate == today)
            {
                candidates.Add(new AlertDTO
                {
                    AlertKey = $"FixedExpense:{entry.Id}:{today:yyyy-MM}",
                    Fingerprint = "Expense:DueToday",
                    Category = AlertCategory.FixedExpense,
                    Severity = AlertSeverity.Info,
                    Title = $"{entry.Name} Due Today",
                    Message = entry.MinimumAmount > 0
                        ? $"Fixed expense '{entry.Name}' is due today ({entry.Currency} {entry.MinimumAmount:N2})"
                        : $"Fixed expense '{entry.Name}' is due today",
                    SafeModeMessage = $"Fixed expense '{entry.Name}' is due today",
                    TargetTab = "Transactions",
                    TargetEntityId = entry.Id,
                    Kind = AlertKind.FixedExpenseDueToday,
                    SubjectName = entry.Name,
                    ReferenceDate = entry.ReferenceDate,
                    MetricValue = entry.MinimumAmount,
                    CurrencyCode = entry.Currency
                });
            }
        }
    }

    private void EvaluateDecreasingGoals(
        IReadOnlyList<GoalDTO> goals,
        List<AlertDTO> candidates)
    {
        foreach (var goal in goals)
        {
            if (goal.GoalType.ProgressionMode != (int)ProgressionMode.DecreasingSuccess)
                continue;

            var (goalName, goalKind, categoryName) = goal.GoalType switch
            {
                SpendingLimitGoalTypeOutputDTO => ("Spending Limit", AlertGoalKind.SpendingLimit, (string?)null),
                ReduceExpenseCategoryGoalTypeOutputDTO r => ($"Reduce {r.CategoryName}", AlertGoalKind.ReduceExpenseCategory, r.CategoryName),
                BitcoinHodlGoalTypeOutputDTO => ("Bitcoin HODL", AlertGoalKind.BitcoinHodl, (string?)null),
                _ => ("Decreasing Goal", AlertGoalKind.Other, (string?)null)
            };

            if (goal.State == (int)GoalStates.Failed)
            {
                candidates.Add(new AlertDTO
                {
                    AlertKey = $"Goal:{goal.Id}",
                    Fingerprint = "Goal:Failed",
                    Category = AlertCategory.DecreasingGoal,
                    Severity = AlertSeverity.Warning,
                    Title = $"{goalName} Failed",
                    Message = $"Goal '{goalName}' has exceeded its limit ({goal.Progress:F0}%)",
                    SafeModeMessage = $"Goal '{goalName}' has failed",
                    TargetTab = "Transactions",
                    TargetEntityId = goal.Id,
                    Kind = AlertKind.DecreasingGoalFailed,
                    GoalKind = goalKind,
                    SubjectName = categoryName,
                    MetricValue = goal.Progress
                });
            }
            else if (goal.State == (int)GoalStates.Open && goal.Progress >= _settings.DecreasingGoalWarningPercent)
            {
                candidates.Add(new AlertDTO
                {
                    AlertKey = $"Goal:{goal.Id}",
                    Fingerprint = "Goal:OpenThreshold",
                    Category = AlertCategory.DecreasingGoal,
                    Severity = AlertSeverity.Info,
                    Title = $"{goalName} Approaching Limit",
                    Message = $"Goal '{goalName}' is at {goal.Progress:F0}% of its limit",
                    SafeModeMessage = $"Goal '{goalName}' is approaching its limit",
                    TargetTab = "Transactions",
                    TargetEntityId = goal.Id,
                    Kind = AlertKind.DecreasingGoalApproachingLimit,
                    GoalKind = goalKind,
                    SubjectName = categoryName,
                    MetricValue = goal.Progress
                });
            }
        }
    }

    private static bool TryApplyAcknowledgement(
        AlertDTO candidate,
        IReadOnlyDictionary<string, AlertAcknowledgementDTO> acksByKey,
        DateTime utcNow,
        GetActiveAlertsQuery query,
        out AlertDTO resolved)
    {
        if (!acksByKey.TryGetValue(candidate.AlertKey, out var ack) ||
            !string.Equals(ack.Fingerprint, candidate.Fingerprint, StringComparison.Ordinal))
        {
            resolved = candidate;
            return true;
        }

        if (ack.IsDismissed)
        {
            if (query.IncludeDismissed)
            {
                resolved = candidate with { IsDismissed = true };
                return true;
            }

            resolved = candidate;
            return false;
        }

        if (ack.SnoozedUntilUtc.HasValue && ack.SnoozedUntilUtc.Value > utcNow)
        {
            if (query.IncludeSnoozed)
            {
                resolved = candidate with
                {
                    IsSnoozed = true,
                    SnoozedUntil = ack.SnoozedUntilUtc
                };
                return true;
            }

            resolved = candidate;
            return false;
        }

        resolved = candidate;
        return true;
    }
}
