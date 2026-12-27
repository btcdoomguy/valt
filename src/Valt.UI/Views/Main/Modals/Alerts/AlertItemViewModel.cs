using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Valt.App.Modules.Alerts.DTOs;
using Valt.UI.Lang;

namespace Valt.UI.Views.Main.Modals.Alerts;

public sealed partial class AlertItemViewModel : ObservableObject
{
    private bool _isSecureMode;

    public AlertDTO Dto { get; }

    public AlertItemViewModel(AlertDTO dto, bool isSecureMode)
    {
        Dto = dto;
        _isSecureMode = isSecureMode;
    }

    public string Title => FormatTitle();

    public string DisplayMessage => _isSecureMode ? FormatSafeMessage() : FormatMessage();

    public string SeverityLabel => Dto.Severity switch
    {
        AlertSeverity.Critical => language.Alerts_Severity_Critical,
        AlertSeverity.Warning => language.Alerts_Severity_Warning,
        _ => language.Alerts_Severity_Info
    };

    public string SeverityIconGlyph => Dto.Severity switch
    {
        AlertSeverity.Critical => "\uE000",
        AlertSeverity.Warning => "\uE002",
        _ => "\uE88E"
    };

    public string CategoryLabel => Dto.Category switch
    {
        AlertCategory.BtcLoan => language.Alerts_Category_BtcLoan,
        AlertCategory.LeveragedPosition => language.Alerts_Category_LeveragedPosition,
        AlertCategory.LiquidityPool => language.Alerts_Category_LiquidityPool,
        AlertCategory.FixedExpense => language.Alerts_Category_FixedExpense,
        AlertCategory.DecreasingGoal => language.Alerts_Category_DecreasingGoal,
        _ => string.Empty
    };

    public bool IsCritical => Dto.Severity == AlertSeverity.Critical;
    public bool IsWarning => Dto.Severity == AlertSeverity.Warning;
    public bool IsInfo => Dto.Severity == AlertSeverity.Info;

    public bool IsSnoozed => Dto.IsSnoozed;
    public bool IsDismissed => Dto.IsDismissed;
    public bool CanAcknowledge => !Dto.IsSnoozed && !Dto.IsDismissed;
    public bool HasStatusChip => Dto.IsSnoozed || Dto.IsDismissed;

    public string StatusChipText => Dto.IsSnoozed && Dto.SnoozedUntil is { } until
        ? string.Format(language.Alerts_SnoozedUntil, until.ToLocalTime().ToString("g"))
        : Dto.IsDismissed
            ? language.Alerts_DismissedBadge
            : string.Empty;

    public double CardOpacity => Dto.IsSnoozed || Dto.IsDismissed ? 0.65 : 1.0;

    public void SetSecureMode(bool isEnabled)
    {
        if (_isSecureMode == isEnabled)
            return;

        _isSecureMode = isEnabled;
        OnPropertyChanged(nameof(DisplayMessage));
    }

    private string FormatTitle()
    {
        if (Dto.Kind == AlertKind.None)
            return Dto.Title;

        var culture = CultureInfo.CurrentUICulture;
        var subject = Dto.SubjectName ?? string.Empty;

        return Dto.Kind switch
        {
            AlertKind.LoanLtvDanger => string.Format(culture, language.Alerts_Kind_LoanLtvDanger_Title, subject),
            AlertKind.LoanLtvWarning => string.Format(culture, language.Alerts_Kind_LoanLtvWarning_Title, subject),
            AlertKind.LoanRepaymentOverdue => string.Format(culture, language.Alerts_Kind_LoanRepaymentOverdue_Title, subject),
            AlertKind.LoanRepaymentDueSoon => string.Format(culture, language.Alerts_Kind_LoanRepaymentDueSoon_Title, subject),
            AlertKind.LeveragedPositionAtRisk => string.Format(culture, language.Alerts_Kind_LeverageAtRisk_Title, subject),
            AlertKind.LiquidityPoolBelowRange => string.Format(culture, language.Alerts_Kind_LpBelowRange_Title, subject),
            AlertKind.LiquidityPoolAboveRange => string.Format(culture, language.Alerts_Kind_LpAboveRange_Title, subject),
            AlertKind.FixedExpenseOverdue => string.Format(culture, language.Alerts_Kind_FixedExpenseOverdue_Title, subject),
            AlertKind.FixedExpenseDueToday => string.Format(culture, language.Alerts_Kind_FixedExpenseDueToday_Title, subject),
            AlertKind.DecreasingGoalFailed => string.Format(culture, language.Alerts_Kind_GoalFailed_Title, FormatGoalName(culture, subject)),
            AlertKind.DecreasingGoalApproachingLimit => string.Format(culture, language.Alerts_Kind_GoalApproaching_Title, FormatGoalName(culture, subject)),
            _ => Dto.Title
        };
    }

    private string FormatMessage()
    {
        if (Dto.Kind == AlertKind.None)
            return Dto.Message;

        var culture = CultureInfo.CurrentUICulture;
        var subject = Dto.SubjectName ?? string.Empty;

        return Dto.Kind switch
        {
            AlertKind.LoanLtvDanger => Dto.MetricValue.HasValue
                ? string.Format(culture, language.Alerts_Kind_LoanLtvDanger_MsgWithLtv, subject, Dto.MetricValue.Value)
                : string.Format(culture, language.Alerts_Kind_LoanLtvDanger_MsgNoLtv, subject),
            AlertKind.LoanLtvWarning => Dto.MetricValue.HasValue
                ? string.Format(culture, language.Alerts_Kind_LoanLtvWarning_MsgWithLtv, subject, Dto.MetricValue.Value)
                : string.Format(culture, language.Alerts_Kind_LoanLtvWarning_MsgNoLtv, subject),
            AlertKind.LoanRepaymentOverdue => string.Format(
                culture,
                language.Alerts_Kind_LoanRepaymentOverdue_Msg,
                subject,
                Dto.ReferenceDate?.ToString("d", culture) ?? string.Empty),
            AlertKind.LoanRepaymentDueSoon => string.Format(
                culture,
                language.Alerts_Kind_LoanRepaymentDueSoon_Msg,
                subject,
                Dto.DaysCount ?? 0),
            AlertKind.LeveragedPositionAtRisk => Dto.MetricValue.HasValue
                ? string.Format(culture, language.Alerts_Kind_LeverageAtRisk_MsgWithDist, subject, Dto.MetricValue.Value)
                : string.Format(culture, language.Alerts_Kind_LeverageAtRisk_MsgNoDist, subject),
            AlertKind.LiquidityPoolBelowRange => string.Format(culture, language.Alerts_Kind_LpBelowRange_Msg, subject),
            AlertKind.LiquidityPoolAboveRange => string.Format(culture, language.Alerts_Kind_LpAboveRange_Msg, subject),
            AlertKind.FixedExpenseOverdue => string.Format(
                culture,
                language.Alerts_Kind_FixedExpenseOverdue_Msg,
                subject,
                Dto.ReferenceDate?.ToString("d", culture) ?? string.Empty),
            AlertKind.FixedExpenseDueToday => Dto.MetricValue is > 0
                ? string.Format(
                    culture,
                    language.Alerts_Kind_FixedExpenseDueToday_MsgWithAmount,
                    subject,
                    Dto.CurrencyCode ?? string.Empty,
                    Dto.MetricValue.Value)
                : string.Format(culture, language.Alerts_Kind_FixedExpenseDueToday_MsgNoAmount, subject),
            AlertKind.DecreasingGoalFailed => string.Format(
                culture,
                language.Alerts_Kind_GoalFailed_Msg,
                FormatGoalName(culture, subject),
                Dto.MetricValue ?? 0m),
            AlertKind.DecreasingGoalApproachingLimit => string.Format(
                culture,
                language.Alerts_Kind_GoalApproaching_Msg,
                FormatGoalName(culture, subject),
                Dto.MetricValue ?? 0m),
            _ => Dto.Message
        };
    }

    private string FormatSafeMessage()
    {
        if (Dto.Kind == AlertKind.None)
            return Dto.SafeModeMessage;

        var culture = CultureInfo.CurrentUICulture;
        var subject = Dto.SubjectName ?? string.Empty;

        return Dto.Kind switch
        {
            AlertKind.LoanLtvDanger => string.Format(culture, language.Alerts_Kind_LoanLtvDanger_Safe, subject),
            AlertKind.LoanLtvWarning => string.Format(culture, language.Alerts_Kind_LoanLtvWarning_Safe, subject),
            AlertKind.LoanRepaymentOverdue => string.Format(culture, language.Alerts_Kind_LoanRepaymentOverdue_Safe, subject),
            AlertKind.LoanRepaymentDueSoon => string.Format(culture, language.Alerts_Kind_LoanRepaymentDueSoon_Safe, subject),
            AlertKind.LeveragedPositionAtRisk => string.Format(culture, language.Alerts_Kind_LeverageAtRisk_Safe, subject),
            AlertKind.LiquidityPoolBelowRange => string.Format(culture, language.Alerts_Kind_LpBelowRange_Msg, subject),
            AlertKind.LiquidityPoolAboveRange => string.Format(culture, language.Alerts_Kind_LpAboveRange_Msg, subject),
            AlertKind.FixedExpenseOverdue => string.Format(culture, language.Alerts_Kind_FixedExpenseOverdue_Safe, subject),
            AlertKind.FixedExpenseDueToday => string.Format(culture, language.Alerts_Kind_FixedExpenseDueToday_Safe, subject),
            AlertKind.DecreasingGoalFailed => string.Format(culture, language.Alerts_Kind_GoalFailed_Safe, FormatGoalName(culture, subject)),
            AlertKind.DecreasingGoalApproachingLimit => string.Format(culture, language.Alerts_Kind_GoalApproaching_Safe, FormatGoalName(culture, subject)),
            _ => Dto.SafeModeMessage
        };
    }

    private string FormatGoalName(CultureInfo culture, string subject) => Dto.GoalKind switch
    {
        AlertGoalKind.SpendingLimit => language.Alerts_GoalName_SpendingLimit,
        AlertGoalKind.ReduceExpenseCategory => string.Format(culture, language.Alerts_GoalName_ReduceCategory, subject),
        AlertGoalKind.BitcoinHodl => language.Alerts_GoalName_BitcoinHodl,
        _ => language.Alerts_GoalName_Default
    };
}
