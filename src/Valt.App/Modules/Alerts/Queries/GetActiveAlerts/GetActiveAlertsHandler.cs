using Valt.App.Kernel.Queries;
using Valt.App.Modules.Alerts.Contracts;
using Valt.App.Modules.Alerts.DTOs;
using Valt.App.Modules.Assets.Contracts;
using Valt.App.Modules.Assets.DTOs;
using Valt.App.Modules.Budget.FixedExpenses.Contracts;
using Valt.App.Modules.Goals.Contracts;
using Valt.Core.Kernel.Abstractions.Time;
using Valt.Core.Modules.Assets;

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
                    TargetEntityId = asset.Id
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
                    TargetEntityId = asset.Id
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
                        TargetEntityId = asset.Id
                    });
                }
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
