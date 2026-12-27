using System.Globalization;
using System.Resources;
using Valt.UI.Lang;

namespace Valt.Tests.UI.Lang;

[TestFixture]
public class AlertsLocalizationTests
{
    private static readonly string[] Phase67Keys =
    {
        "Main_Alerts_Tooltip_Empty",
        "Main_Alerts_Tooltip_Count",
        "Alerts_Title",
        "Alerts_ShowSnoozedDismissed",
        "Alerts_ResetDismissed",
        "Alerts_GoToItem",
        "Alerts_Snooze24h",
        "Alerts_Snooze7d",
        "Alerts_Dismiss",
        "Alerts_SnoozedUntil",
        "Alerts_DismissedBadge",
        "Alerts_Severity_Critical",
        "Alerts_Severity_Warning",
        "Alerts_Severity_Info",
        "Alerts_Category_BtcLoan",
        "Alerts_Category_LeveragedPosition",
        "Alerts_Category_LiquidityPool",
        "Alerts_Category_FixedExpense",
        "Alerts_Category_DecreasingGoal",
        "Alerts_Empty_Title",
        "Alerts_Empty_Message",
        "Alerts_Close",
        "Settings_Tab_Alerts",
        "Settings_Alerts_EnableLoans",
        "Settings_Alerts_EnableLeverage",
        "Settings_Alerts_EnableLiquidityPools",
        "Settings_Alerts_EnableFixedExpenses",
        "Settings_Alerts_EnableGoals",
        "Settings_Alerts_LoanRepaymentLeadDays",
        "Settings_Alerts_DecreasingGoalWarningPercent",
        "Alerts_GoalName_SpendingLimit",
        "Alerts_GoalName_ReduceCategory",
        "Alerts_GoalName_BitcoinHodl",
        "Alerts_GoalName_Default",
        "Alerts_Kind_LoanLtvDanger_Title",
        "Alerts_Kind_LoanLtvDanger_MsgWithLtv",
        "Alerts_Kind_LoanLtvDanger_MsgNoLtv",
        "Alerts_Kind_LoanLtvDanger_Safe",
        "Alerts_Kind_LoanLtvWarning_Title",
        "Alerts_Kind_LoanLtvWarning_MsgWithLtv",
        "Alerts_Kind_LoanLtvWarning_MsgNoLtv",
        "Alerts_Kind_LoanLtvWarning_Safe",
        "Alerts_Kind_LoanRepaymentOverdue_Title",
        "Alerts_Kind_LoanRepaymentOverdue_Msg",
        "Alerts_Kind_LoanRepaymentOverdue_Safe",
        "Alerts_Kind_LoanRepaymentDueSoon_Title",
        "Alerts_Kind_LoanRepaymentDueSoon_Msg",
        "Alerts_Kind_LoanRepaymentDueSoon_Safe",
        "Alerts_Kind_LeverageAtRisk_Title",
        "Alerts_Kind_LeverageAtRisk_MsgWithDist",
        "Alerts_Kind_LeverageAtRisk_MsgNoDist",
        "Alerts_Kind_LeverageAtRisk_Safe",
        "Alerts_Kind_LpBelowRange_Title",
        "Alerts_Kind_LpBelowRange_Msg",
        "Alerts_Kind_LpAboveRange_Title",
        "Alerts_Kind_LpAboveRange_Msg",
        "Alerts_Kind_FixedExpenseOverdue_Title",
        "Alerts_Kind_FixedExpenseOverdue_Msg",
        "Alerts_Kind_FixedExpenseOverdue_Safe",
        "Alerts_Kind_FixedExpenseDueToday_Title",
        "Alerts_Kind_FixedExpenseDueToday_MsgWithAmount",
        "Alerts_Kind_FixedExpenseDueToday_MsgNoAmount",
        "Alerts_Kind_FixedExpenseDueToday_Safe",
        "Alerts_Kind_GoalFailed_Title",
        "Alerts_Kind_GoalFailed_Msg",
        "Alerts_Kind_GoalFailed_Safe",
        "Alerts_Kind_GoalApproaching_Title",
        "Alerts_Kind_GoalApproaching_Msg",
        "Alerts_Kind_GoalApproaching_Safe"
    };

    [TestCase("en-US")]
    [TestCase("pt-BR")]
    [TestCase("es")]
    public void AllPhase67Keys_ResolveNonEmptyInAllSupportedCultures(string cultureName)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        var rm = new ResourceManager(typeof(language));

        foreach (var key in Phase67Keys)
        {
            var value = rm.GetString(key, culture);
            Assert.That(value, Is.Not.Null.And.Not.Empty, $"Missing or empty key '{key}' for culture '{cultureName}'");
        }
    }
}
