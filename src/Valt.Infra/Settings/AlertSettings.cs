using Valt.App.Kernel.Notifications;
using Valt.App.Modules.Alerts.Contracts;
using Valt.Infra.DataAccess;

namespace Valt.Infra.Settings;

public partial class AlertSettings : BaseSettings, IAlertSettings
{
    private bool _enableLoanAlerts = true;
    private bool _enableLeverageAlerts = true;
    private bool _enableLiquidityPoolAlerts = true;
    private bool _enableFixedExpenseAlerts = true;
    private bool _enableGoalAlerts = true;
    private int _loanRepaymentLeadDays = 7;
    private int _decreasingGoalWarningPercent = 80;

    public AlertSettings(ILocalDatabase localDatabase, INotificationPublisher notificationPublisher)
        : base(localDatabase, notificationPublisher)
    {
        if (localDatabase.HasDatabaseOpen)
            Load();
    }

    [PersistableSetting]
    public bool EnableLoanAlerts
    {
        get => _enableLoanAlerts;
        set => SetProperty(ref _enableLoanAlerts, value);
    }

    [PersistableSetting]
    public bool EnableLeverageAlerts
    {
        get => _enableLeverageAlerts;
        set => SetProperty(ref _enableLeverageAlerts, value);
    }

    [PersistableSetting]
    public bool EnableLiquidityPoolAlerts
    {
        get => _enableLiquidityPoolAlerts;
        set => SetProperty(ref _enableLiquidityPoolAlerts, value);
    }

    [PersistableSetting]
    public bool EnableFixedExpenseAlerts
    {
        get => _enableFixedExpenseAlerts;
        set => SetProperty(ref _enableFixedExpenseAlerts, value);
    }

    [PersistableSetting]
    public bool EnableGoalAlerts
    {
        get => _enableGoalAlerts;
        set => SetProperty(ref _enableGoalAlerts, value);
    }

    [PersistableSetting]
    public int LoanRepaymentLeadDays
    {
        get => _loanRepaymentLeadDays;
        set => SetProperty(ref _loanRepaymentLeadDays, value);
    }

    [PersistableSetting]
    public int DecreasingGoalWarningPercent
    {
        get => _decreasingGoalWarningPercent;
        set => SetProperty(ref _decreasingGoalWarningPercent, value);
    }

    protected sealed override void LoadDefaults()
    {
        EnableLoanAlerts = true;
        EnableLeverageAlerts = true;
        EnableLiquidityPoolAlerts = true;
        EnableFixedExpenseAlerts = true;
        EnableGoalAlerts = true;
        LoanRepaymentLeadDays = 7;
        DecreasingGoalWarningPercent = 80;
    }
}
