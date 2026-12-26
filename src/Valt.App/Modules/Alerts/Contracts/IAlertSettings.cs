namespace Valt.App.Modules.Alerts.Contracts;

public interface IAlertSettings
{
    bool EnableLoanAlerts { get; }
    bool EnableLeverageAlerts { get; }
    bool EnableLiquidityPoolAlerts { get; }
    bool EnableFixedExpenseAlerts { get; }
    bool EnableGoalAlerts { get; }
    int LoanRepaymentLeadDays { get; }
    int DecreasingGoalWarningPercent { get; }
}
