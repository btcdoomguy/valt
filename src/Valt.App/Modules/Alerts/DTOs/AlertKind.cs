namespace Valt.App.Modules.Alerts.DTOs;

public enum AlertKind
{
    None = 0,
    LoanLtvDanger = 1,
    LoanLtvWarning = 2,
    LoanRepaymentOverdue = 3,
    LoanRepaymentDueSoon = 4,
    LeveragedPositionAtRisk = 5,
    LiquidityPoolBelowRange = 6,
    LiquidityPoolAboveRange = 7,
    FixedExpenseOverdue = 8,
    FixedExpenseDueToday = 9,
    DecreasingGoalFailed = 10,
    DecreasingGoalApproachingLimit = 11
}

public enum AlertGoalKind
{
    None = 0,
    SpendingLimit = 1,
    ReduceExpenseCategory = 2,
    BitcoinHodl = 3,
    Other = 4
}
