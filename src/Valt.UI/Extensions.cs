using System;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Valt.App.Kernel.Notifications;
using Valt.Infra.Kernel.Scopes;
using Valt.Infra.Modules.Budget.Categories;
using Valt.UI.Base;
using Valt.UI.Handlers;
using Valt.UI.Services;
using Valt.UI.Services.BitcoinQuotes;
using Valt.UI.Services.FontScaling;
using Valt.UI.Services.Theming;
using Valt.UI.State;
using Valt.UI.Views;
using Valt.UI.Views.Main;
using Valt.UI.Views.Main.Controls;
using Valt.UI.Views.Main.Modals.About;
using Valt.UI.Views.Main.Modals.Alerts;
using Valt.UI.Views.Main.Modals.ChangeCategoryTransactions;
using Valt.UI.Views.Main.Modals.ChangePassword;
using Valt.UI.Views.Main.Modals.CreateDatabase;
using Valt.UI.Views.Main.Modals.FixedExpenseEditor;
using Valt.UI.Views.Main.Modals.FixedExpenseHistory;
using Valt.UI.Views.Main.Modals.FixedExpenseOverview;
using Valt.UI.Views.Main.Modals.GoalSummary;
using Valt.UI.Views.Main.Modals.IconSelector;
using Valt.UI.Views.Main.Modals.InitialSelection;
using Valt.UI.Views.Main.Modals.InputPassword;
using Valt.UI.Views.Main.Modals.ManageAccount;
using Valt.UI.Views.Main.Modals.ManageCategories;
using Valt.UI.Views.Main.Modals.ManageFixedExpenses;
using Valt.UI.Views.Main.Modals.TransactionEditor;
using Valt.UI.Views.Main.Modals.Settings;
using Valt.UI.Views.Main.Modals.StatusDisplay;
using Valt.UI.Views.Main.Tabs.Assets;
using Valt.UI.Views.Main.Tabs.AvgPrice;
using Valt.UI.Views.Main.Tabs.Reports;
using Valt.UI.Views.Main.Tabs.Reports.Panels;
using Valt.UI.Services.LocalStorage;
using Valt.UI.Views.Main.Modals.AvgPriceLineEditor;
using Valt.UI.Views.Main.Modals.ManageAvgPriceProfiles;
using Valt.UI.Views.Main.Modals.ImportWizard;
using Valt.UI.Views.Main.Modals.ManageGoal;
using Valt.UI.Views.Main.Modals.ConversionCalculator;
using Valt.UI.Views.Main.Modals.ManageAccountGroup;
using Valt.UI.Views.Main.Modals.ManageAssetGroup;
using Valt.UI.Views.Main.Modals.ManageAssetGroupsList;
using Valt.UI.Views.Main.Modals.ManageAsset;
using Valt.UI.Views.Main.Modals.LeverageSimulator;
using Valt.UI.Views.Main.Modals.BtcLoanSimulator;
using Valt.UI.UserControls;
using Valt.UI.Views.Main.Modals.PriceHistory;
using Valt.UI.Views.Main.Modals.SimulatedPricesConfig;
using Valt.UI.Views.Main.Modals.FixedPriceConfig;
using Valt.UI.Views.Main.Modals.SpendingEvolution;
using Valt.UI.Views.Main.Modals.Tips;
using Valt.UI.Views.Main.Modals.UpdateLoanState;
using Valt.UI.Views.Main.Modals.LoanStateHistory;
using Valt.UI.Views.Main.Modals.SoldAssetHistory;
using Valt.UI.Views.Main.Modals.DateSoldPrompt;
using Valt.UI.Views.Main.Modals.ReportsCategoryFilterConfig;
using Valt.UI.Views.Main.Tabs.Transactions;

namespace Valt.UI;

public static class Extensions
{
    public static IServiceCollection AddValtUI(this IServiceCollection services, ILocalStorageService localStorageService)
    {
        services.AddSingleton(localStorageService);
        services.AddTransient<MainViewModel>();
        
        //controls
        services.AddTransient<LiveRatesViewModel>();
        services.AddSingleton<UpdateIndicatorViewModel>();

        //pages
        services.AddSingleton<TransactionsViewModel>();
        services.AddSingleton<ReportsViewModel>();
        services.AddSingleton<AvgPriceViewModel>();
        services.AddSingleton<AssetsViewModel>();

        //panel ViewModels
        services.AddSingleton<FixedExpensesPanelViewModel>();
        services.AddSingleton<GoalsPanelViewModel>();
        services.AddSingleton<IndicatorsPanelViewModel>();
        services.AddSingleton<WealthPanelViewModel>();
        services.AddSingleton<BtcStackPanelViewModel>();
        services.AddSingleton<SimulatedPricesPanelViewModel>();
        services.AddSingleton<LeveragePositionsPanelViewModel>();
        services.AddSingleton<ILeveragePositionsPanelViewModel>(sp => sp.GetRequiredService<LeveragePositionsPanelViewModel>());
        services.AddSingleton<BtcLoansPanelViewModel>();
        services.AddSingleton<IBtcLoansPanelViewModel>(sp => sp.GetRequiredService<BtcLoansPanelViewModel>());
        services.AddSingleton<BurnRatePanelViewModel>();
        //factory method for pages
        services.AddSingleton<Func<MainViewTabNames, ValtTabViewModel>>(services => pageNames =>
        {
            return pageNames switch
            {
                MainViewTabNames.TransactionsPageContent => services.GetRequiredService<TransactionsViewModel>(),
                MainViewTabNames.ReportsPageContent => services.GetRequiredService<ReportsViewModel>(),
                MainViewTabNames.AvgPricePageContent => services.GetRequiredService<AvgPriceViewModel>(),
                MainViewTabNames.AssetsPageContent => services.GetRequiredService<AssetsViewModel>(),
                _ => throw new ArgumentOutOfRangeException(nameof(pageNames), pageNames, null)
            };
        });
        services.AddSingleton<IPageFactory, PageFactory>();
        services.AddSingleton<IDatabaseLifecycleService, DatabaseLifecycleService>();
        services.AddSingleton<ITransactionSelectionService, TransactionSelectionService>();
        services.AddSingleton<ITransactionDetailsBuilder, TransactionDetailsBuilder>();
        services.AddSingleton<IAssetFormBuilder, AssetFormBuilder>();
        services.AddSingleton<IAutoSatRefreshService, AutoSatRefreshService>();
        
        //transactions tabs
        services.AddSingleton<TransactionListViewModel>();
        //factory method for the transactions tabs
        services.AddSingleton<Func<TransactionsTabNames, ValtViewModel>>(services => tabNames =>
        {
            return tabNames switch
            {
                TransactionsTabNames.List => services.GetRequiredService<TransactionListViewModel>(),
                _ => throw new ArgumentOutOfRangeException(nameof(tabNames), tabNames, null)
            };
        });
        services.AddSingleton<ITransactionTabFactory, TransactionTabFactory>();

        //modals
        services.AddTransient<AboutViewModel>();
        services.AddTransient<InitialSelectionViewModel>();
        services.AddTransient<CreateDatabaseViewModel>();
        services.AddTransient<ChangePasswordViewModel>();
        services.AddTransient<ChangeCategoryTransactionsViewModel>();
        services.AddTransient<InputPasswordViewModel>();
        services.AddTransient<ManageAccountViewModel>();
        services.AddTransient<ManageCategoriesViewModel>();
        services.AddTransient<TransactionEditorViewModel>();
        services.AddTransient<IconSelectorViewModel>();
        services.AddTransient<StatusDisplayViewModel>();
        services.AddTransient<SettingsViewModel>();
        services.AddTransient<ManageFixedExpensesViewModel>();
        services.AddTransient<FixedExpenseEditorViewModel>();
        services.AddTransient<ManageAvgPriceProfilesViewModel>();
        services.AddTransient<AvgPriceLineEditorViewModel>();
        services.AddTransient<FixedExpenseHistoryViewModel>();
        services.AddTransient<ImportWizardViewModel>();
        services.AddTransient<ManageGoalViewModel>();
        services.AddTransient<ConversionCalculatorViewModel>();
        services.AddTransient<ManageAccountGroupViewModel>();
        services.AddTransient<ManageAssetGroupViewModel>();
        services.AddTransient<ManageAssetGroupsListViewModel>();
        services.AddTransient<ManageAssetViewModel>();
        services.AddTransient<LeverageSimulatorViewModel>();
        services.AddTransient<BtcLoanSimulatorViewModel>();
        services.AddTransient<PriceHistoryViewModel>();
        services.AddTransient<SimulatedPricesConfigViewModel>();
        services.AddTransient<FixedPriceConfigViewModel>();
        services.AddTransient<TipsViewModel>();
        services.AddTransient<FixedExpenseOverviewViewModel>();
        services.AddTransient<SpendingEvolutionViewModel>();
        services.AddTransient<UpdateLoanStateViewModel>();
        services.AddTransient<LoanStateHistoryViewModel>();
        services.AddTransient<SoldAssetHistoryViewModel>();
        services.AddTransient<DateSoldPromptViewModel>();
        services.AddTransient<ReportsCategoryFilterConfigViewModel>();
        services.AddTransient<GoalSummaryViewModel>();
        services.AddTransient<AlertsViewModel>();

        //other
        services.AddSingleton<IInitialCategoryNameLanguageProvider, InitialCategoryNameLanguageProvider>();
        services.AddSingleton<IBitcoinQuoteProvider, BitcoinQuoteProvider>();


        //factory method for modals
        services.AddSingleton<Func<ApplicationModalNames, ValtBaseWindow>>(services => modalNames =>
        {
            return modalNames switch
            {
                ApplicationModalNames.About => new AboutView()
                {
                    DataContext = services.GetRequiredService<AboutViewModel>(),
                },
                ApplicationModalNames.InitialSelection => new InitialSelectionView()
                {
                    DataContext = services.GetRequiredService<InitialSelectionViewModel>(),
                },
                ApplicationModalNames.CreateDatabase => new CreateDatabaseView()
                {
                    DataContext = services.GetRequiredService<CreateDatabaseViewModel>(),
                },
                ApplicationModalNames.ChangePassword => new ChangePasswordView()
                {
                    DataContext = services.GetRequiredService<ChangePasswordViewModel>(),
                },
                ApplicationModalNames.ChangeCategoryTransactions => new ChangeCategoryTransactionsView()
                {
                    DataContext = services.GetRequiredService<ChangeCategoryTransactionsViewModel>(),
                },
                ApplicationModalNames.InputPassword => new InputPasswordView()
                {
                    DataContext = services.GetRequiredService<InputPasswordViewModel>(),
                },
                ApplicationModalNames.ManageAccount => new ManageAccountView()
                {
                    DataContext = services.GetRequiredService<ManageAccountViewModel>(),
                },
                ApplicationModalNames.ManageCategories => new ManageCategoriesView()
                {
                    DataContext = services.GetRequiredService<ManageCategoriesViewModel>(),
                },
                ApplicationModalNames.TransactionEditor => new TransactionEditorView()
                {
                    DataContext = services.GetRequiredService<TransactionEditorViewModel>(),
                },
                ApplicationModalNames.IconSelector => new IconSelectorView()
                {
                    DataContext = services.GetRequiredService<IconSelectorViewModel>(),
                },
                ApplicationModalNames.StatusDisplay => new StatusDisplayView()
                {
                    DataContext = services.GetRequiredService<StatusDisplayViewModel>(),
                },
                ApplicationModalNames.Settings => new SettingsView()
                {
                    DataContext = services.GetRequiredService<SettingsViewModel>(),
                },
                ApplicationModalNames.ManageFixedExpenses => new ManageFixedExpensesView()
                {
                    DataContext = services.GetRequiredService<ManageFixedExpensesViewModel>(),
                },
                ApplicationModalNames.FixedExpenseEditor => new FixedExpenseEditorView()
                {
                    DataContext = services.GetRequiredService<FixedExpenseEditorViewModel>(),
                },
                ApplicationModalNames.AvgPriceProfileManager => new ManageAvgPriceProfilesView()
                {
                    DataContext = services.GetRequiredService<ManageAvgPriceProfilesViewModel>(),
                },
                ApplicationModalNames.AvgPriceLineEditor => new AvgPriceLineEditorView()
                {
                    DataContext = services.GetRequiredService<AvgPriceLineEditorViewModel>(),
                },
                ApplicationModalNames.FixedExpenseHistory => new FixedExpenseHistoryView()
                {
                    DataContext = services.GetRequiredService<FixedExpenseHistoryViewModel>(),
                },
                ApplicationModalNames.ImportWizard => new ImportWizardView()
                {
                    DataContext = services.GetRequiredService<ImportWizardViewModel>(),
                },
                ApplicationModalNames.ManageGoal => new ManageGoalView()
                {
                    DataContext = services.GetRequiredService<ManageGoalViewModel>(),
                },
                ApplicationModalNames.ConversionCalculator => new ConversionCalculatorView()
                {
                    DataContext = services.GetRequiredService<ConversionCalculatorViewModel>(),
                },
                ApplicationModalNames.ManageAccountGroup => new ManageAccountGroupView()
                {
                    DataContext = services.GetRequiredService<ManageAccountGroupViewModel>(),
                },
                ApplicationModalNames.ManageAssetGroup => new ManageAssetGroupView()
                {
                    DataContext = services.GetRequiredService<ManageAssetGroupViewModel>(),
                },
                ApplicationModalNames.ManageAssetGroupsList => new ManageAssetGroupsListView()
                {
                    DataContext = services.GetRequiredService<ManageAssetGroupsListViewModel>(),
                },
                ApplicationModalNames.ManageAsset => new ManageAssetView()
                {
                    DataContext = services.GetRequiredService<ManageAssetViewModel>(),
                },
                ApplicationModalNames.LeverageSimulator => new LeverageSimulatorView()
                {
                    DataContext = services.GetRequiredService<LeverageSimulatorViewModel>(),
                },
                ApplicationModalNames.BtcLoanSimulator => new BtcLoanSimulatorView()
                {
                    DataContext = services.GetRequiredService<BtcLoanSimulatorViewModel>(),
                },
                ApplicationModalNames.PriceHistory => new PriceHistoryView()
                {
                    DataContext = services.GetRequiredService<PriceHistoryViewModel>(),
                },
                ApplicationModalNames.SimulatedPricesConfig => new SimulatedPricesConfigView()
                {
                    DataContext = services.GetRequiredService<SimulatedPricesConfigViewModel>(),
                },
                ApplicationModalNames.Tips => new TipsView()
                {
                    DataContext = services.GetRequiredService<TipsViewModel>(),
                },
                ApplicationModalNames.FixedExpenseOverview => new FixedExpenseOverviewView()
                {
                    DataContext = services.GetRequiredService<FixedExpenseOverviewViewModel>(),
                },
                ApplicationModalNames.SpendingEvolution => new SpendingEvolutionView()
                {
                    DataContext = services.GetRequiredService<SpendingEvolutionViewModel>(),
                },
                ApplicationModalNames.FixedPriceConfig => new FixedPriceConfigView()
                {
                    DataContext = services.GetRequiredService<FixedPriceConfigViewModel>(),
                },
                ApplicationModalNames.UpdateLoanState => new UpdateLoanStateView()
                {
                    DataContext = services.GetRequiredService<UpdateLoanStateViewModel>(),
                },
                ApplicationModalNames.LoanStateHistory => new LoanStateHistoryView()
                {
                    DataContext = services.GetRequiredService<LoanStateHistoryViewModel>(),
                },
                ApplicationModalNames.SoldAssetHistory => new SoldAssetHistoryView()
                {
                    DataContext = services.GetRequiredService<SoldAssetHistoryViewModel>(),
                },
                ApplicationModalNames.DateSoldPrompt => new DateSoldPromptView()
                {
                    DataContext = services.GetRequiredService<DateSoldPromptViewModel>(),
                },
                ApplicationModalNames.ReportsCategoryFilterConfig => new ReportsCategoryFilterConfigView()
                {
                    DataContext = services.GetRequiredService<ReportsCategoryFilterConfigViewModel>(),
                },
                ApplicationModalNames.GoalSummary => new GoalSummaryView()
                {
                    DataContext = services.GetRequiredService<GoalSummaryViewModel>(),
                },
                ApplicationModalNames.Alerts => new AlertsView()
                {
                    DataContext = services.GetRequiredService<AlertsViewModel>(),
                },
                _ => throw new ArgumentOutOfRangeException(nameof(modalNames), modalNames, null)
            };
        });
        services.AddSingleton<IModalFactory, ModalFactory>();
        services.AddSingleton<IModalLauncher, ModalLauncher>();

        //state objects
        services.AddSingleton<RatesState>();
        services.AddSingleton<AccountsTotalState>();
        services.AddSingleton<CustomBtcPriceState>();
        services.AddSingleton<FilterState>();
        services.AddSingleton<LiveRateState>();
        services.AddSingleton<SecureModeState>();
        services.AddSingleton<TabRefreshState>();
        services.AddSingleton<LastTransactionDateState>();

        //theming
        services.AddSingleton<IThemeService, ThemeService>();

        //font scaling
        services.AddSingleton<IFontScaleService, FontScaleService>();

        //fire-and-forget runner
        services.AddSingleton<IFireAndForgetTaskRunner, FireAndForgetTaskRunner>();

        //notification handlers (bridge handlers to forward to WeakReferenceMessenger)
        services.Scan(scan => scan
            .FromAssemblyOf<LivePriceUpdateUIHandler>()
            .AddClasses(classes => classes.Where(type =>
                type.GetInterfaces().Any(i =>
                    i.IsGenericType &&
                    i.GetGenericTypeDefinition() == typeof(INotificationHandler<>))), publicOnly: false)
            .AsImplementedInterfaces()
            .WithScopedLifetime());

        return services;
    }

    public static ServiceProvider SetAsContextScope(this ServiceProvider serviceProvider)
    {
        serviceProvider.GetRequiredService<IContextScope>().SetCustomServiceProvider(serviceProvider);
        return serviceProvider;
    }
}