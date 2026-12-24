using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Valt.App.Kernel.Queries;
using Valt.App.Modules.Assets.DTOs;
using Valt.App.Modules.Assets.Queries.GetBtcLoansDashboard;
using Valt.App.Modules.BtcDenominatedMetrics.DTOs;
using Valt.App.Modules.BtcDenominatedMetrics.Queries;
using Valt.App.Modules.LoanReports.DTOs;
using Valt.App.Modules.LoanReports.Queries;
using Valt.App.Modules.SpendingAnalytics.DTOs;
using Valt.App.Modules.SpendingAnalytics.Queries;
using Valt.App.Modules.Assets.Queries.GetVisibleAssets;
using Valt.App.Modules.Budget.Accounts.Queries.GetAccounts;
using Valt.App.Modules.Budget.Categories.Queries.GetCategories;
using Valt.Core.Common;
using Valt.Core.Kernel.Abstractions.Time;
using Valt.Core.Modules.Assets;
using Valt.Core.Modules.Budget.Accounts;
using Valt.Core.Modules.Budget.Categories;
using Valt.Infra.Crawlers.Indicators;
using Valt.Infra.Kernel;
using Valt.Infra.Modules.Configuration;
using Valt.Infra.Modules.Reports;
using Valt.Infra.Modules.Reports.AllTimeHigh;
using Valt.Infra.Modules.Reports.MaxBtcStack;
using Valt.Infra.Modules.Reports.ExpensesByCategory;
using Valt.Infra.Modules.Reports.IncomeByCategory;
using Valt.Infra.Modules.Reports.MonthlyTotals;
using Valt.Infra.Modules.Reports.Statistics;
using Valt.Infra.Modules.Reports.WealthOverview;
using Valt.Infra.Settings;
using Valt.UI.Base;

using Valt.UI.Lang;
using Valt.UI.Services;
using Valt.UI.Services.MessageBoxes;
using Valt.UI.State;
using Valt.UI.State.Events;
using static Valt.UI.State.AccountsTotalState;
using Valt.UI.UserControls;
using Valt.UI.Views.Main.Modals.SimulatedPricesConfig;
using Valt.UI.Views.Main.Modals.FixedPriceConfig;
using Valt.UI.Views.Main.Modals.ReportsCategoryFilterConfig;
using Valt.UI.Views.Main.Tabs.Reports.Models;
using Valt.UI.Views.Main.Tabs.Reports.Panels;

namespace Valt.UI.Views.Main.Tabs.Reports;

public partial class ReportsViewModel : ValtTabViewModel, IDisposable
{
    private readonly IAllTimeHighReport _allTimeHighReport = null!;
    private readonly IMaxBtcStackReport _maxBtcStackReport = null!;
    private readonly IMonthlyTotalsReport _monthlyTotalsReport = null!;
    private readonly IExpensesByCategoryReport _expensesByCategoryReport = null!;
    private readonly IIncomeByCategoryReport _incomeByCategoryReport = null!;
    private readonly IStatisticsReport _statisticsReport = null!;
    private readonly IWealthOverviewReport _wealthOverviewReport = null!;
    private readonly IReportDataProviderFactory _reportDataProviderFactory = null!;
    private readonly CurrencySettings _currencySettings = null!;
    private readonly IClock _clock = null!;
    private readonly ILogger<ReportsViewModel> _logger = null!;
    private readonly AccountsTotalState _accountsTotalState = null!;
    private readonly RatesState _ratesState = null!;
    private readonly CustomBtcPriceState _customBtcPriceState = null!;
    private readonly SecureModeState _secureModeState = null!;
    private readonly IConfigurationManager _configurationManager = null!;
    private readonly IModalFactory _modalFactory = null!;
    private readonly IQueryDispatcher _queryDispatcher = null!;
    private readonly IIndicatorCache _indicatorCache = null!;
    private readonly IFireAndForgetTaskRunner _runner = null!;
    private readonly IndicatorsPanelViewModel _indicatorsPanel;
    private readonly WealthPanelViewModel _wealthPanel;
    private readonly BtcStackPanelViewModel _btcStackPanel;
    private readonly SimulatedPricesPanelViewModel _simulatedPricesPanel;
    private readonly ILeveragePositionsPanelViewModel _leveragePanel;
    private readonly IBtcLoansPanelViewModel _btcLoansPanel;
    private readonly BurnRatePanelViewModel _burnRatePanel;

    // Cached provider for the lifetime of the tab being active
    private IReportDataProvider? _cachedProvider;

    // Cached excluded category IDs for analytics panels
    private IReadOnlySet<string> _analyticsExcludedCategoryIds = new HashSet<string>();

    // Cached ATH fiat value for reuse by leverage positions panel
    private decimal? _allTimeHighFiatValue;

    // Cached baselines for O(1) live KPI updates without rebuilding ReportDataProvider
    private AllTimeHighData? _allTimeHighBaseline;
    private StatisticsData? _statisticsBaseline;

    // Tab visibility gating and coalescing debounce for live-price KPI refreshes
    private bool _isTabActive = true;
    private bool _isLiveKpiStale;
    private CancellationTokenSource? _liveRefreshDebounceCts;
    private readonly Lock _debounceLock = new();

    public int LiveRefreshDebounceDelayMs { get; set; } = 200;

    public bool IsLiveKpiStale
    {
        get
        {
            lock (_debounceLock)
            {
                return _isLiveKpiStale;
            }
        }
    }

    [ObservableProperty] private DashboardData _wealthData = DashboardData.Empty;
    [ObservableProperty] private DashboardData _allTimeHighData = DashboardData.Empty;
    [ObservableProperty] private DashboardData _btcStackData = DashboardData.Empty;
    [ObservableProperty] private DashboardData _leveragePositionsData = DashboardData.Empty;
    [ObservableProperty] private DashboardData _btcLoansData = DashboardData.Empty;
    [ObservableProperty] private DashboardData _statisticsData = DashboardData.Empty;
    [ObservableProperty] private DashboardData _simulatedPricesData = DashboardData.Empty;
    [ObservableProperty] private DashboardData _indicatorsData = DashboardData.Empty;
    [ObservableProperty] private DashboardData _burnRateData = DashboardData.Empty;
    [ObservableProperty] private AvaloniaList<MonthlyReportItemViewModel> _monthlyReportItems = new();
    [ObservableProperty] private ExpensesByCategoryChartData _expensesByCategoryChartData = new();
    [ObservableProperty] private WealthOverviewChartData _wealthOverviewChartData = new();
    [ObservableProperty] private WealthOverviewPeriod _selectedWealthOverviewPeriod = WealthOverviewPeriod.Monthly;
    [ObservableProperty] private int _selectedWealthOverviewMaxElements = 12;
    [ObservableProperty] private DateTime _filterMainDate;
    [ObservableProperty] private DateRange _filterRange = new(DateTime.MinValue, DateTime.MinValue);
    [ObservableProperty] private DateTime _categoryFilterMainDate;
    [ObservableProperty] private DateRange _categoryFilterRange = new(DateTime.MinValue, DateTime.MinValue);

    [ObservableProperty] private bool _isWealthLoading = true;
    [ObservableProperty] private bool _isAllTimeHighLoading = true;
    [ObservableProperty] private bool _isBtcStackLoading = true;
    [ObservableProperty] private bool _isLeveragePositionsLoading = true;
    [ObservableProperty] private bool _isLeveragePositionsVisible;
    [ObservableProperty] private bool _isBtcLoansLoading = true;
    [ObservableProperty] private bool _isBtcLoansVisible;
    [ObservableProperty] private bool _isBurnRateLoading = true;
    [ObservableProperty] private bool _isBurnRateVisible;
    [ObservableProperty] private bool _isStatisticsLoading = true;
    [ObservableProperty] private bool _isSimulatedPricesLoading = true;
    [ObservableProperty] private bool _isIndicatorsLoading = true;
    [ObservableProperty] private bool _isMonthlyTotalsLoading = true;
    [ObservableProperty] private bool _isSpendingByCategoriesLoading = true;
    [ObservableProperty] private bool _isIncomeByCategoriesLoading = true;
    [ObservableProperty] private bool _isWealthOverviewLoading = true;
    
    // Fixed price simulation
    [ObservableProperty] private decimal? _customBtcPrice;
    [ObservableProperty] private string _currentBtcPriceFormatted = string.Empty;
    [ObservableProperty] private bool _isCustomPriceActive;
    [ObservableProperty] private string _simulateButtonText = string.Empty;

    public bool IsSecureModeEnabled => _secureModeState.IsEnabled;

    public IndicatorsPanelViewModel IndicatorsPanel => _indicatorsPanel;
    public WealthPanelViewModel WealthPanel => _wealthPanel;
    public BtcStackPanelViewModel BtcStackPanel => _btcStackPanel;
    public SimulatedPricesPanelViewModel SimulatedPricesPanel => _simulatedPricesPanel;

    // Pie chart filter collections (expenses)
    [ObservableProperty] private AvaloniaList<SelectItem> _availableAccounts = new();
    [ObservableProperty] private AvaloniaList<SelectItem> _selectedAccounts = new();
    [ObservableProperty] private AvaloniaList<SelectItem> _availableCategories = new();
    [ObservableProperty] private AvaloniaList<SelectItem> _selectedCategories = new();

    // Income by category
    [ObservableProperty] private IncomeByCategoryChartData _incomeByCategoryChartData = new();
    [ObservableProperty] private FixedVsVariableChartData _fixedVsVariableChartData = new();
    [ObservableProperty] private BtcDenominatedMetricsChartData _btcDenominatedMetricsChartData = new();
    [ObservableProperty] private StackVelocityChartData _stackVelocityChartData = new();
    [ObservableProperty] private LoanCostChartData _loanCostChartData = new();
    [ObservableProperty] private LiquidationDistanceChartData _liquidationDistanceChartData = new();

    [ObservableProperty] private bool _isFixedVsVariableLoading = true;
    [ObservableProperty] private bool _isFixedVsVariableEmpty;
    [ObservableProperty] private bool _hasNoFixedExpenses;
    [ObservableProperty] private bool _isBtcMetricsLoading = true;
    [ObservableProperty] private bool _isStackVelocityLoading = true;
    [ObservableProperty] private bool _isBtcMetricsEmpty;
    [ObservableProperty] private bool _isStackVelocityEmpty;
    [ObservableProperty] private bool _isBtcMetricsError;
    [ObservableProperty] private bool _isStackVelocityError;
    [ObservableProperty] private bool _isLoanReportsLoading = true;
    [ObservableProperty] private bool _isLoanReportsVisible;
    [ObservableProperty] private bool _isLoanReportsEmpty;
    [ObservableProperty] private bool _isLoanReportsError;

    private BtcDenominatedMetricsDataDto? _lastBtcMetricsData;

    private CancellationTokenSource? _filterDebounceTokenSource;
    private const int FilterDebounceDelayMs = 300;

    private bool _ready;

    public ReportsViewModel(IAllTimeHighReport allTimeHighReport,
        IMaxBtcStackReport maxBtcStackReport,
        IMonthlyTotalsReport monthlyTotalsReport,
        IExpensesByCategoryReport expensesByCategoryReport,
        IIncomeByCategoryReport incomeByCategoryReport,
        IStatisticsReport statisticsReport,
        IWealthOverviewReport wealthOverviewReport,
        IReportDataProviderFactory reportDataProviderFactory,
        CurrencySettings currencySettings,
        IClock clock,
        ILogger<ReportsViewModel> logger,
        AccountsTotalState accountsTotalState,
        RatesState ratesState,
        CustomBtcPriceState customBtcPriceState,
        SecureModeState secureModeState,
        IConfigurationManager configurationManager,
        IModalFactory modalFactory,
        IQueryDispatcher queryDispatcher,
        IIndicatorCache indicatorCache,
        IFireAndForgetTaskRunner runner,
        IndicatorsPanelViewModel indicatorsPanel,
        WealthPanelViewModel wealthPanel,
        BtcStackPanelViewModel btcStackPanel,
        SimulatedPricesPanelViewModel simulatedPricesPanel,
        ILeveragePositionsPanelViewModel leveragePanel,
        IBtcLoansPanelViewModel btcLoansPanel,
        BurnRatePanelViewModel burnRatePanel)
    {
        _allTimeHighReport = allTimeHighReport;
        _maxBtcStackReport = maxBtcStackReport;
        _monthlyTotalsReport = monthlyTotalsReport;
        _expensesByCategoryReport = expensesByCategoryReport;
        _incomeByCategoryReport = incomeByCategoryReport;
        _statisticsReport = statisticsReport;
        _wealthOverviewReport = wealthOverviewReport;
        _reportDataProviderFactory = reportDataProviderFactory;
        _currencySettings = currencySettings;
        _clock = clock;
        _logger = logger;
        _accountsTotalState = accountsTotalState;
        _ratesState = ratesState;
        _customBtcPriceState = customBtcPriceState;
        _secureModeState = secureModeState;
        _configurationManager = configurationManager;
        _modalFactory = modalFactory;
        _queryDispatcher = queryDispatcher;
        _indicatorCache = indicatorCache;
        _runner = runner;
        _indicatorsPanel = indicatorsPanel;
        _wealthPanel = wealthPanel;
        _btcStackPanel = btcStackPanel;
        _simulatedPricesPanel = simulatedPricesPanel;
        _leveragePanel = leveragePanel;
        _btcLoansPanel = btcLoansPanel;
        _burnRatePanel = burnRatePanel;

        _wealthPanel.PropertyChanged += OnWealthPanelPropertyChanged;
        _btcStackPanel.PropertyChanged += OnBtcStackPanelPropertyChanged;
        _simulatedPricesPanel.PropertyChanged += OnSimulatedPricesPanelPropertyChanged;
        _indicatorsPanel.PropertyChanged += OnIndicatorsPanelPropertyChanged;
        _leveragePanel.PropertyChanged += OnLeveragePanelPropertyChanged;
        _btcLoansPanel.PropertyChanged += OnBtcLoansPanelPropertyChanged;
        _burnRatePanel.PropertyChanged += OnBurnRatePanelPropertyChanged;

        SimulateButtonText = language.Reports_SimulateButton;
        UpdateCurrentBtcPriceFormatted();

        _secureModeState.PropertyChanged += OnSecureModeStatePropertyChanged;

        FilterMainDate = CategoryFilterMainDate = _clock.GetCurrentDateTimeUtc();
        FilterRange = new DateRange(new DateTime(FilterMainDate.Year, 1, 1), new DateTime(FilterMainDate.Year, 12, 31));
        var currentMonth = new DateTime(CategoryFilterMainDate.Year, CategoryFilterMainDate.Month, 1);
        CategoryFilterRange = new DateRange(currentMonth, currentMonth.AddMonths(1).AddDays(-1));

        SelectedAccounts.CollectionChanged += OnSelectedFiltersChanged;
        SelectedCategories.CollectionChanged += OnSelectedFiltersChanged;

        WeakReferenceMessenger.Default.Register<SettingsChangedMessage>(this, (recipient, message) =>
        {
            switch (message.PropertyName)
            {
                case nameof(CurrencySettings.MainFiatCurrency):
                    IsAllTimeHighLoading = true;
                    IsStatisticsLoading = true;
                    IsSimulatedPricesLoading = true;
                    IsMonthlyTotalsLoading = true;
                    IsSpendingByCategoriesLoading = true;
                    IsIncomeByCategoriesLoading = true;
                    IsWealthOverviewLoading = true;
                    IsBtcLoansLoading = true;
                    IsBurnRateLoading = true;
                    // Reload data when currency changes
                    ReloadDataAndFetchAllReportsAsync().FireAndForgetSafeAsync(_runner, _logger);
                    _simulatedPricesPanel.Refresh();
                    _btcLoansPanel.RefreshAsync().FireAndForgetSafeAsync(_runner, _logger);
                    _burnRatePanel.SetCategoryFilter(GetSelectedAnalyticsCategoryIds());
                    _burnRatePanel.RefreshAsync().FireAndForgetSafeAsync(_runner, _logger);
                    break;
            }
        });

        _accountsTotalState.PropertyChanged += OnAccountsTotalStatePropertyChanged;
        _ratesState.PropertyChanged += OnRatesStatePropertyChanged;

        WeakReferenceMessenger.Default.Register<AssetSummaryUpdatedMessage>(this, (recipient, message) =>
        {
            RefreshAssetDependentPanels();
        });

        WeakReferenceMessenger.Default.Register<IndicatorsUpdatedMessage>(this, (recipient, message) =>
        {
            Dispatcher.UIThread.Post(() => _indicatorsPanel.UpdateIndicatorsData(message.Snapshot));
        });

        _ready = true;
    }

    public void Initialize()
    {
        if (Design.IsDesignMode)
            return;

        lock (_debounceLock)
        {
            _isLiveKpiStale = false;
        }

        // Temporarily disable event handlers to prevent cascading updates during initialization
        _ready = false;
        try
        {
            _ = PrepareAccountsAndCategoriesList();
            LoadReportsAnalyticsCategoryFilter();
        }
        finally
        {
            _ready = true;
        }

        LoadDataAndFetchAllReportsAsync()
            .ContinueWith(async _ =>
            {
                await RefreshAssetDependentPanelsAsync();
            }, TaskScheduler.Default)
            .Unwrap()
            .FireAndForgetSafeAsync(_runner, _logger);
        _wealthPanel.Refresh();
        _btcStackPanel.Refresh();
        _simulatedPricesPanel.Refresh();
        _indicatorsPanel.RefreshAsync().FireAndForgetSafeAsync(_runner, _logger);
    }

    public void Activate()
    {
        bool shouldRefresh;
        lock (_debounceLock)
        {
            _isTabActive = true;
            shouldRefresh = _isLiveKpiStale;
            _isLiveKpiStale = false;
        }

        if (shouldRefresh)
        {
            RefreshLiveKpiPanelsAsync().FireAndForgetSafeAsync(_runner, _logger);
        }
    }

    public void Deactivate()
    {
        lock (_debounceLock)
        {
            _isTabActive = false;
            _liveRefreshDebounceCts?.Cancel();
            _liveRefreshDebounceCts?.Dispose();
            _liveRefreshDebounceCts = null;
        }
    }

    /// <summary>
    /// Unloads the cached provider to free memory when the tab is no longer active
    /// </summary>
    public void UnloadData()
    {
        _cachedProvider = null;
        _logger.LogDebug("Report data provider unloaded");
    }

    private async Task<IReportDataProvider> GetOrCreateProviderAsync()
    {
        _cachedProvider ??= await _reportDataProviderFactory.CreateAsync();
        return _cachedProvider;
    }

    private async Task LoadDataAndFetchAllReportsAsync()
    {
        // Create and cache the provider with parallel data loading
        _cachedProvider = await _reportDataProviderFactory.CreateAsync();

        // Determine the best default period based on transaction history
        SelectedWealthOverviewPeriod = DetermineDefaultWealthOverviewPeriod(_cachedProvider);

        await FetchAllReportsAsync(_cachedProvider);
    }

    private WealthOverviewPeriod DetermineDefaultWealthOverviewPeriod(IReportDataProvider provider)
    {
        if (provider.AllTransactions.Count == 0)
            return WealthOverviewPeriod.Monthly;

        var today = _clock.GetCurrentLocalDate();
        var minDate = provider.MinTransactionDate;
        var daysDiff = today.DayNumber - minDate.DayNumber;

        // Calculate approximate data points for each period
        var weeksOfData = daysDiff / 7;
        var monthsOfData = ((today.Year - minDate.Year) * 12) + (today.Month - minDate.Month);

        // Start with Daily, upgrade when at least 4 data points available
        // If 4+ months of data, use Monthly
        if (monthsOfData >= 4)
            return WealthOverviewPeriod.Monthly;

        // If 4+ weeks of data, use Weekly
        if (weeksOfData >= 4)
            return WealthOverviewPeriod.Weekly;

        // Default to Daily for new users
        return WealthOverviewPeriod.Daily;
    }

    private async Task ReloadDataAndFetchAllReportsAsync()
    {
        // Force refresh the provider (data might have changed)
        _cachedProvider = await _reportDataProviderFactory.CreateAsync(forceRefresh: true);

        await FetchAllReportsAsync(_cachedProvider);
    }

    private async Task FetchAllReportsAsync(IReportDataProvider provider)
    {
        await Task.WhenAll(
            FetchMonthlyTotalsAsync(provider),
            FetchExpensesByCategoryAsync(provider),
            FetchIncomeByCategoryAsync(provider),
            FetchFixedVsVariableAsync(),
            FetchBtcMetricsAndStackVelocityAsync(),
            FetchLoanReportsAsync(),
            FetchAllTimeHighDataAsync(provider),
            FetchMaxBtcStackDataAsync(provider),
            FetchStatisticsDataAsync(provider),
            FetchWealthOverviewAsync(provider));
    }

    private async Task PrepareAccountsAndCategoriesList()
    {
        AvailableAccounts.Clear();
        SelectedAccounts.Clear();
        AvailableCategories.Clear();
        SelectedCategories.Clear();

        var accounts = await GetFilterableAccounts();

        AvailableAccounts.AddRange(accounts);
        SelectedAccounts.AddRange(AvailableAccounts);

        var categoriesDto = await _queryDispatcher.DispatchAsync(new GetCategoriesQuery());
        if (categoriesDto?.Items is not null)
        {
            var parsedCategories = categoriesDto.Items
                .Select(c => new SelectItem(c.Id, c.Name))
                .OrderBy(x => x.Name)
                .ToList();

            AvailableCategories.AddRange(parsedCategories);
            SelectedCategories.AddRange(AvailableCategories);
        }

        // Apply saved expense category filter
        var expenseExcluded = _configurationManager.GetExpensesCategoryFilterExcludedIds().ToHashSet();
        if (expenseExcluded.Count > 0)
        {
            var toRemove = SelectedCategories.Where(c => expenseExcluded.Contains(c.Id)).ToList();
            foreach (var item in toRemove)
                SelectedCategories.Remove(item);
        }
    }

    private void LoadReportsAnalyticsCategoryFilter()
    {
        var excludedIds = _configurationManager.GetReportsAnalyticsCategoryFilterExcludedIds();
        _analyticsExcludedCategoryIds = excludedIds.ToHashSet();
    }

    private string[] GetSelectedAnalyticsCategoryIds()
    {
        if (_analyticsExcludedCategoryIds.Count == 0)
            return Array.Empty<string>();

        return AvailableCategories
            .Where(c => !_analyticsExcludedCategoryIds.Contains(c.Id))
            .Select(c => c.Id)
            .ToArray();
    }

    private async Task<IEnumerable<SelectItem>> GetFilterableAccounts()
    {
        var allAccounts = await _queryDispatcher.DispatchAsync(new GetAccountsQuery());
        if (allAccounts is null)
            return [];

        var hiddenAccountIds = allAccounts
            .Where(x => !x.Visible)
            .Select(x => x.Id)
            .ToHashSet();

        var hiddenAccountIdsWithTransactions = new HashSet<string>();
        if (hiddenAccountIds.Count > 0 && _cachedProvider?.TransactionsByDate is not null)
        {
            var startDate = DateOnly.FromDateTime(CategoryFilterRange.Start);
            var endDate = DateOnly.FromDateTime(CategoryFilterRange.End);

            foreach (var (date, transactions) in _cachedProvider.TransactionsByDate)
            {
                if (date < startDate || date > endDate)
                    continue;

                foreach (var t in transactions)
                {
                    var fromId = t.FromAccountId.ToString();
                    if (hiddenAccountIds.Contains(fromId))
                        hiddenAccountIdsWithTransactions.Add(fromId);
                    var toId = t.ToAccountId?.ToString();
                    if (toId is not null && hiddenAccountIds.Contains(toId))
                        hiddenAccountIdsWithTransactions.Add(toId);
                }
            }
        }

        return allAccounts
            .Where(x => x.Visible || hiddenAccountIdsWithTransactions.Contains(x.Id))
            .OrderByDescending(x => x.Visible)
            .Select(x => new SelectItem(x.Id, x.Name));
    }

    private async Task RefreshAvailableAccounts()
    {
        var previousSelectedIds = SelectedAccounts.Select(x => x.Id).ToHashSet();

        SelectedAccounts.CollectionChanged -= OnSelectedFiltersChanged;

        try
        {
            var accounts = (await GetFilterableAccounts()).ToList();

            AvailableAccounts.Clear();
            SelectedAccounts.Clear();

            AvailableAccounts.AddRange(accounts);
            SelectedAccounts.AddRange(accounts.Where(a => previousSelectedIds.Contains(a.Id)));
        }
        finally
        {
            SelectedAccounts.CollectionChanged += OnSelectedFiltersChanged;
        }
    }

    partial void OnFilterRangeChanged(DateRange value)
    {
        if (!_ready) return;

        IsMonthlyTotalsLoading = true;
        IsFixedVsVariableLoading = true;
        IsBtcMetricsLoading = true;
        IsStackVelocityLoading = true;
        IsLoanReportsLoading = true;
        FetchReportsWithDateRangeFilterAsync().FireAndForgetSafeAsync(_runner, _logger);
    }

    private async Task FetchReportsWithDateRangeFilterAsync()
    {
        var provider = await GetOrCreateProviderAsync();
        await Task.WhenAll(
            FetchMonthlyTotalsAsync(provider),
            FetchFixedVsVariableAsync(),
            FetchBtcMetricsAndStackVelocityAsync(),
            FetchLoanReportsAsync());
    }

    private async Task FetchMonthlyTotalsWithProviderAsync()
    {
        var provider = await GetOrCreateProviderAsync();
        await FetchMonthlyTotalsAsync(provider);
    }

    partial void OnCategoryFilterRangeChanged(DateRange value)
    {
        if (!_ready) return;

        _ = RefreshAvailableAccounts();
        IsSpendingByCategoriesLoading = true;
        IsIncomeByCategoriesLoading = true;
        FetchCategoriesWithProviderAsync().FireAndForgetSafeAsync(_runner, _logger);
    }

    private async Task FetchCategoriesWithProviderAsync()
    {
        var provider = await GetOrCreateProviderAsync();
        await Task.WhenAll(
            FetchExpensesByCategoryAsync(provider),
            FetchIncomeByCategoryAsync(provider));
    }

    private void OnSelectedFiltersChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (!_ready) return;

        // Cancel any pending debounced fetch
        _filterDebounceTokenSource?.Cancel();
        _filterDebounceTokenSource = new CancellationTokenSource();

        IsSpendingByCategoriesLoading = true;
        IsIncomeByCategoriesLoading = true;
        IsBtcMetricsLoading = true;
        IsStackVelocityLoading = true;
        IsLoanReportsLoading = true;
        DebouncedFetchCategoriesAsync(_filterDebounceTokenSource.Token).FireAndForgetSafeAsync(_runner, _logger);
    }

    private async Task DebouncedFetchCategoriesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(FilterDebounceDelayMs, cancellationToken);
            var provider = await GetOrCreateProviderAsync();
            await Task.WhenAll(
                FetchExpensesByCategoryAsync(provider),
                FetchIncomeByCategoryAsync(provider),
                FetchBtcMetricsAndStackVelocityAsync(),
                FetchLoanReportsAsync());
        }
        catch (TaskCanceledException)
        {
            // Debounce cancelled, ignore
        }
    }

    [RelayCommand]
    private async Task SaveExpensesCategoryFilter()
    {
        var ownerWindow = GetUserControlOwnerWindow?.Invoke();
        if (ownerWindow is null) return;

        var confirmed = await MessageBoxHelper.ShowQuestionAsync(
            language.Reports_CategoryFilter_SaveConfirmTitle,
            language.Reports_CategoryFilter_SaveConfirmMessage,
            ownerWindow);

        if (!confirmed) return;

        var selectedIds = SelectedCategories.Select(c => c.Id).ToHashSet();
        var excludedIds = AvailableCategories.Where(c => !selectedIds.Contains(c.Id)).Select(c => c.Id);
        _configurationManager.SetExpensesCategoryFilterExcludedIds(excludedIds);

        await MessageBoxHelper.ShowAlertAsync(
            language.Reports_CategoryFilter_SaveConfirmTitle,
            language.Reports_CategoryFilter_SaveSuccess,
            ownerWindow);
    }

    [RelayCommand]
    private void LoadExpensesCategoryFilter()
    {
        var excludedIds = _configurationManager.GetExpensesCategoryFilterExcludedIds().ToHashSet();
        if (excludedIds.Count == 0)
        {
            // No saved filter — select all
            SelectedCategories.Clear();
            SelectedCategories.AddRange(AvailableCategories);
            return;
        }

        var newSelection = AvailableCategories.Where(c => !excludedIds.Contains(c.Id)).ToList();
        SelectedCategories.Clear();
        SelectedCategories.AddRange(newSelection);
    }

    private async Task FetchAllTimeHighDataAsync(IReportDataProvider provider)
    {
        try
        {
            var fiatCurrency = FiatCurrency.GetFromCode(_currencySettings.MainFiatCurrency);

            var allTimeHighData = await _allTimeHighReport.GetAsync(fiatCurrency, provider);
            _allTimeHighBaseline = allTimeHighData;

            var liveAth = _accountsTotalState.CurrentWealth.NetWorthInMainFiatCurrency > 0
                ? _allTimeHighReport.ApplyLiveWealth(
                    allTimeHighData,
                    _accountsTotalState.CurrentWealth.NetWorthInMainFiatCurrency,
                    _clock.GetCurrentLocalDate())
                : null;
            var effectiveAth = liveAth ?? allTimeHighData;
            var dashboardData = BuildAllTimeHighDashboardData(effectiveAth, fiatCurrency);

            await RunOnUiThread(() =>
            {
                AllTimeHighData = dashboardData;
                IsAllTimeHighLoading = false;
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching all time high data");
            await RunOnUiThread(() =>
            {
                AllTimeHighData = new DashboardData(language.Reports_AllTimeHigh_Title,
                    new ObservableCollection<RowItem>
                    {
                        new(language.Error, ex.Message)
                    },
                    Icon: "\uE8E5");
                IsAllTimeHighLoading = false;
            });
        }
    }

    private DashboardData BuildAllTimeHighDashboardData(AllTimeHighData allTimeHighData, FiatCurrency fiatCurrency)
    {
        var rows = new ObservableCollection<RowItem>
        {
            new(language.Reports_AllTimeHigh_AllTimeHigh,
                $"{CurrencyDisplay.FormatFiat(allTimeHighData.Value, fiatCurrency.Code)}"),
            new(language.Reports_AllTimeHigh_Date, allTimeHighData.Date.ToString()),
            new(language.Reports_AllTimeHigh_DaysUnderWater, allTimeHighData.DaysUnderWater.ToString()),
            new(language.Reports_AllTimeHigh_DeclineFromAth, $"{allTimeHighData.DeclineFromAth}%",
                RightTextForeground: DashboardDataBrushes.ForAthDifference(allTimeHighData.DeclineFromAth))
        };

        if (allTimeHighData.MaxDrawdownDate.HasValue && allTimeHighData.MaxDrawdownPercent.HasValue)
        {
            rows.Add(RowItem.Separator());
            rows.Add(new RowItem(language.Reports_AllTimeHigh_MaxDrawdownPercent,
                $"{allTimeHighData.MaxDrawdownPercent.Value}%"));
            rows.Add(new RowItem(language.Reports_AllTimeHigh_MaxDrawdownDate,
                allTimeHighData.MaxDrawdownDate.Value.ToString()));
        }

        // Add BTC price to hit ATH calculation
        var targetAthValue = allTimeHighData.Value.Value;
        _allTimeHighFiatValue = targetAthValue;
        _leveragePanel.AllTimeHighFiatValue = _allTimeHighFiatValue;

        if (allTimeHighData.DeclineFromAth < 0)
        {
            var currentWealth = _accountsTotalState.CurrentWealth;
            var currentFiat = currentWealth.WealthInMainFiatCurrency;
            var currentBtcInBtc = currentWealth.WealthInSats / 100_000_000m;

            if (currentBtcInBtc > 0)
            {
                var requiredBtcPriceValue = targetAthValue - currentFiat;

                if (requiredBtcPriceValue > 0)
                {
                    var requiredBtcPrice = requiredBtcPriceValue / currentBtcInBtc;
                    rows.Add(new RowItem(language.Reports_AllTimeHigh_BtcPriceToHitAth,
                        CurrencyDisplay.FormatFiat(requiredBtcPrice, fiatCurrency.Code)));
                }
            }
        }

        return new DashboardData(language.Reports_AllTimeHigh_Title, rows, Icon: "\uE8E5");
    }

    private async Task FetchStatisticsDataAsync(IReportDataProvider provider)
    {
        try
        {
            var fiatCurrency = FiatCurrency.GetFromCode(_currencySettings.MainFiatCurrency);
            var currentWealth = _accountsTotalState.CurrentWealth;

            // Get current wealth in main fiat currency
            var currentWealthInFiat = currentWealth.AllWealthInMainFiatCurrency;

            // Use the centralized analytics excluded category set
            var excludedCategoryIds = _analyticsExcludedCategoryIds;

            var statisticsData = await _statisticsReport.GetAsync(
                fiatCurrency,
                currentWealthInFiat,
                provider,
                excludedCategoryIds.Count > 0 ? excludedCategoryIds : null);

            _statisticsBaseline = statisticsData;
            var dashboardData = BuildStatisticsDashboardData(statisticsData, fiatCurrency);

            await RunOnUiThread(() =>
            {
                StatisticsData = dashboardData;
                IsStatisticsLoading = false;
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching statistics data");
            await RunOnUiThread(() =>
            {
                StatisticsData = new DashboardData(language.Reports_Statistics_Title,
                    new ObservableCollection<RowItem>
                        {
                            new(language.Error, ex.Message)
                        },
                    Icon: "\uE4FC");
                IsStatisticsLoading = false;
            });
        }
    }

    private DashboardData BuildStatisticsDashboardData(StatisticsData statisticsData, FiatCurrency fiatCurrency)
    {
        var rows = new ObservableCollection<RowItem>
        {
            new(language.Reports_Statistics_MedianExpenses,
                $"{CurrencyDisplay.FormatFiat(statisticsData.MedianMonthlyExpenses, fiatCurrency.Code)}")
        };

        // Add previous period median and evolution if available
        if (statisticsData.HasMedianMonthlyExpensesPreviousPeriod && statisticsData.MedianMonthlyExpensesPreviousPeriod is not null)
        {
            rows.Add(new RowItem(language.Reports_Statistics_MedianExpensesPrevious,
                $"{CurrencyDisplay.FormatFiat(statisticsData.MedianMonthlyExpensesPreviousPeriod, fiatCurrency.Code)}"));

            if (statisticsData.MedianMonthlyExpensesEvolution.HasValue)
            {
                var evolutionSign = statisticsData.MedianMonthlyExpensesEvolution.Value >= 0 ? "+" : "";
                var evolutionFormatted = $"{evolutionSign}{statisticsData.MedianMonthlyExpensesEvolution.Value}%";
                var evolutionBrush = DashboardDataBrushes.ForYoYEvolution(statisticsData.MedianMonthlyExpensesEvolution.Value);
                rows.Add(new RowItem(language.Reports_Statistics_MedianExpensesEvolution, evolutionFormatted,
                    TooltipContent.Text(language.Reports_Statistics_MedianExpensesEvolution_Tooltip),
                    RightTextForeground: evolutionBrush));
            }
        }

        // Add sat-based median data if available (from AutoSatAmount calculations)
        if (statisticsData.HasMedianMonthlyExpensesSats && statisticsData.MedianMonthlyExpensesSats.HasValue)
        {
            rows.Add(RowItem.Separator());
            var satMedianFormatted = statisticsData.MedianMonthlyExpensesSats.Value.ToString("N0", CultureInfo.CurrentCulture) + " sats";
            rows.Add(new RowItem(language.Reports_Statistics_MedianExpensesSatsLabel, satMedianFormatted));

            if (statisticsData.MedianMonthlyExpensesPreviousPeriodSats.HasValue)
            {
                var prevSatMedianFormatted = statisticsData.MedianMonthlyExpensesPreviousPeriodSats.Value.ToString("N0", CultureInfo.CurrentCulture) + " sats";
                rows.Add(new RowItem(language.Reports_Statistics_MedianExpensesSatsPrevious, prevSatMedianFormatted));

                if (statisticsData.MedianMonthlyExpensesSatsEvolution.HasValue)
                {
                    var satEvolutionSign = statisticsData.MedianMonthlyExpensesSatsEvolution.Value >= 0 ? "+" : "";
                    var satEvolutionFormatted = $"{satEvolutionSign}{statisticsData.MedianMonthlyExpensesSatsEvolution.Value}%";
                    var satEvolutionBrush = DashboardDataBrushes.ForYoYEvolution(statisticsData.MedianMonthlyExpensesSatsEvolution.Value);
                    rows.Add(new RowItem(language.Reports_Statistics_MedianExpensesSatsEvolution, satEvolutionFormatted,
                        TooltipContent.Text(language.Reports_Statistics_MedianExpensesSatsEvolution_Tooltip),
                        RightTextForeground: satEvolutionBrush));
                }
            }
        }

        rows.Add(new RowItem(language.Reports_Statistics_WealthCoverage, statisticsData.WealthCoverageFormatted, TooltipContent.Text(language.Reports_Statistics_WealthCoverage_Tooltip)));

        return new DashboardData(language.Reports_Statistics_Title, rows, Icon: "\uE4FC");
    }

    [RelayCommand]
    private async Task OpenReportsCategoryFilterConfig()
    {
        var ownerWindow = GetUserControlOwnerWindow?.Invoke();
        if (ownerWindow is null)
            return;

        var modal = (ReportsCategoryFilterConfigView)await _modalFactory.CreateAsync(
            ApplicationModalNames.ReportsCategoryFilterConfig,
            ownerWindow);

        var result = await modal.ShowDialogSafeAsync<ReportsCategoryFilterConfigViewModel.Response?>(ownerWindow);

        if (result?.Ok == true)
        {
            LoadReportsAnalyticsCategoryFilter();
            await FetchReportsWithDateRangeFilterAsync();
            IsStatisticsLoading = true;
            var provider = await GetOrCreateProviderAsync();
            await FetchStatisticsDataAsync(provider);
            _burnRatePanel.SetCategoryFilter(GetSelectedAnalyticsCategoryIds());
            await _burnRatePanel.RefreshAsync();
        }
    }

    private void UpdateWealthData()
    {
        _wealthPanel.Refresh();
    }

    private void UpdateBtcStackData()
    {
        _btcStackPanel.Refresh();
    }

    private void UpdateSimulatedPricesData()
    {
        _simulatedPricesPanel.Refresh();
    }

    [RelayCommand]
    private async Task OpenSimulatedPricesConfig()
    {
        var ownerWindow = GetUserControlOwnerWindow?.Invoke();
        if (ownerWindow is null)
            return;

        var modal = (SimulatedPricesConfigView)await _modalFactory.CreateAsync(
            ApplicationModalNames.SimulatedPricesConfig,
            ownerWindow);

        var result = await modal.ShowDialogSafeAsync<SimulatedPricesConfigViewModel.Response?>(ownerWindow);

        if (result?.Ok == true)
        {
            _simulatedPricesPanel.Refresh();
        }
    }

    [RelayCommand]
    private async Task OpenFixedPriceConfig()
    {
        var ownerWindow = GetUserControlOwnerWindow?.Invoke();
        if (ownerWindow is null)
            return;

        var modal = (FixedPriceConfigView)await _modalFactory.CreateAsync(
            ApplicationModalNames.FixedPriceConfig,
            ownerWindow);

        var viewModel = (FixedPriceConfigViewModel)modal.DataContext!;
        viewModel.OwnerWindow = ownerWindow;
        viewModel.CurrencySymbol = _currencySettings.MainFiatCurrency;
        var currentPrice = CustomBtcPrice ?? GetCurrentBtcPriceInMainFiat();
        viewModel.PriceText = currentPrice.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);

        var result = await modal.ShowDialogSafeAsync<FixedPriceConfigViewModel.Response?>(ownerWindow);

        if (result?.Ok == true)
        {
            var mainCurrency = _currencySettings.MainFiatCurrency;
            var fiatRate = _ratesState.FiatRates?.GetValueOrDefault(mainCurrency, 1m) ?? 1m;
            var priceInUsd = result.Price / fiatRate;
            
            CustomBtcPrice = result.Price;
            IsCustomPriceActive = true;
            SimulateButtonText = language.Reports_ChangePriceButton;
            _customBtcPriceState.CustomBtcPriceUsd = priceInUsd;
            UpdateCurrentBtcPriceFormatted();
            TriggerCustomPriceRecalculations();
        }
    }

    [RelayCommand]
    private void ResetFixedPrice()
    {
        CustomBtcPrice = null;
        IsCustomPriceActive = false;
        SimulateButtonText = language.Reports_SimulateButton;
        _customBtcPriceState.CustomBtcPriceUsd = null;
        UpdateCurrentBtcPriceFormatted();
        TriggerCustomPriceRecalculations();
    }

    private void RefreshAssetDependentPanels()
    {
        _leveragePanel.RefreshAsync().FireAndForgetSafeAsync(_runner, _logger);
        _btcLoansPanel.RefreshAsync().FireAndForgetSafeAsync(_runner, _logger);
        _burnRatePanel.SetCategoryFilter(GetSelectedAnalyticsCategoryIds());
        _burnRatePanel.RefreshAsync().FireAndForgetSafeAsync(_runner, _logger);
    }

    private async Task RefreshAssetDependentPanelsAsync()
    {
        await _leveragePanel.RefreshAsync();
        await _btcLoansPanel.RefreshAsync();
        _burnRatePanel.SetCategoryFilter(GetSelectedAnalyticsCategoryIds());
        await _burnRatePanel.RefreshAsync();
    }

    private void TriggerCustomPriceRecalculations()
    {
        _wealthPanel.Refresh();
        _btcStackPanel.Refresh();
        _simulatedPricesPanel.Refresh();
        RefreshAssetDependentPanels();
    }

    private decimal GetCurrentBtcPriceInMainFiat()
    {
        if (_ratesState.BitcoinPrice.HasValue && _ratesState.FiatRates is not null)
        {
            var mainCurrency = _currencySettings.MainFiatCurrency;
            var fiatRate = _ratesState.FiatRates.GetValueOrDefault(mainCurrency, 1m);
            return _ratesState.BitcoinPrice.Value * fiatRate;
        }
        return 0m;
    }

    private void UpdateCurrentBtcPriceFormatted()
    {
        decimal price;
        if (CustomBtcPrice.HasValue)
        {
            price = CustomBtcPrice.Value;
        }
        else if (_ratesState.BitcoinPrice.HasValue && _ratesState.FiatRates is not null)
        {
            var mainCurrency = _currencySettings.MainFiatCurrency;
            var fiatRate = _ratesState.FiatRates.GetValueOrDefault(mainCurrency, 1m);
            price = _ratesState.BitcoinPrice.Value * fiatRate;
        }
        else
        {
            price = 0m;
        }
        
        var currencyCode = _currencySettings.MainFiatCurrency;
        CurrentBtcPriceFormatted = CurrencyDisplay.FormatFiat(price, currencyCode);
    }

    private async Task FetchMaxBtcStackDataAsync(IReportDataProvider provider)
    {
        await _btcStackPanel.FetchMaxBtcStackAsync(provider);
    }

    private async Task FetchExpensesByCategoryAsync(IReportDataProvider provider)
    {
        try
        {
            var filter = new IExpensesByCategoryReport.Filter(
                SelectedAccounts.Select(x => new AccountId(x.Id.ToString())).ToList(),
                SelectedCategories.Select(x => new CategoryId(x.Id.ToString())).ToList());

            var expensesByCategoryData = await _expensesByCategoryReport.GetAsync(
                DateOnly.FromDateTime(CategoryFilterMainDate),
                new DateOnlyRange(DateOnly.FromDateTime(CategoryFilterRange.Start),
                    DateOnly.FromDateTime(CategoryFilterRange.End)),
                FiatCurrency.GetFromCode(_currencySettings.MainFiatCurrency),
                filter,
                provider);

            await RunOnUiThread(() =>
            {
                ExpensesByCategoryChartData.RefreshChart(expensesByCategoryData);
                IsSpendingByCategoriesLoading = false;
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching expenses by category");
            await RunOnUiThread(() => { IsSpendingByCategoriesLoading = false; });
        }
    }

    private async Task FetchIncomeByCategoryAsync(IReportDataProvider provider)
    {
        try
        {
            var filter = new IIncomeByCategoryReport.Filter(
                SelectedAccounts.Select(x => new AccountId(x.Id.ToString())).ToList(),
                SelectedCategories.Select(x => new CategoryId(x.Id.ToString())).ToList());

            var incomeByCategoryData = await _incomeByCategoryReport.GetAsync(
                DateOnly.FromDateTime(CategoryFilterMainDate),
                new DateOnlyRange(DateOnly.FromDateTime(CategoryFilterRange.Start),
                    DateOnly.FromDateTime(CategoryFilterRange.End)),
                FiatCurrency.GetFromCode(_currencySettings.MainFiatCurrency),
                filter,
                provider);

            await RunOnUiThread(() =>
            {
                IncomeByCategoryChartData.RefreshChart(incomeByCategoryData);
                IsIncomeByCategoriesLoading = false;
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching income by category");
            await RunOnUiThread(() => { IsIncomeByCategoriesLoading = false; });
        }
    }

    private async Task FetchMonthlyTotalsAsync(IReportDataProvider provider)
    {
        try
        {
            var monthlyTotalsData = await _monthlyTotalsReport.GetAsync(
                DateOnly.FromDateTime(FilterMainDate),
                new DateOnlyRange(DateOnly.FromDateTime(FilterRange.Start), DateOnly.FromDateTime(FilterRange.End)),
                FiatCurrency.GetFromCode(_currencySettings.MainFiatCurrency),
                provider);

            await RunOnUiThread(() =>
            {
                var currency = FiatCurrency.GetFromCode(_currencySettings.MainFiatCurrency);

                MonthlyReportItems.Clear();
                MonthlyReportItems.AddRange(monthlyTotalsData.Items.Select(x =>
                    new MonthlyReportItemViewModel(currency, x)));

                MonthlyReportItems.Add(new MonthlyReportItemViewModel(currency, monthlyTotalsData.Total));

                IsMonthlyTotalsLoading = false;
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching monthly totals");
            await RunOnUiThread(() => { IsMonthlyTotalsLoading = false; });
        }
    }

    private async Task FetchFixedVsVariableAsync()
    {
        try
        {
            var data = await _queryDispatcher.DispatchAsync(new GetFixedVsVariableQuery
            {
                From = DateOnly.FromDateTime(FilterRange.Start),
                To = DateOnly.FromDateTime(FilterRange.End),
                CategoryIds = GetSelectedAnalyticsCategoryIds()
            });

            await RunOnUiThread(() =>
            {
                HasNoFixedExpenses = data.HasNoFixedExpenses;
                IsFixedVsVariableEmpty = data.Months.Count == 0 && !data.HasNoFixedExpenses;

                if (!data.HasNoFixedExpenses)
                {
                    FixedVsVariableChartData.RefreshChart(data);
                }

                IsFixedVsVariableLoading = false;
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching fixed vs variable expenses");
            await RunOnUiThread(() =>
            {
                HasNoFixedExpenses = false;
                IsFixedVsVariableEmpty = false;
                IsFixedVsVariableLoading = false;
            });
        }
    }

    private async Task FetchBtcMetricsAndStackVelocityAsync()
    {
        try
        {
            var data = await _queryDispatcher.DispatchAsync(new GetBtcDenominatedMetricsQuery
            {
                From = DateOnly.FromDateTime(FilterRange.Start),
                To = DateOnly.FromDateTime(FilterRange.End),
                CategoryIds = GetSelectedAnalyticsCategoryIds(),
                AccountIds = SelectedAccounts.Select(x => x.Id.ToString()).ToArray()
            });

            _lastBtcMetricsData = data;

            await RunOnUiThread(() =>
            {
                BtcDenominatedMetricsChartData.RefreshChart(data);
                IsBtcMetricsEmpty = data.Months.Count == 0;
                IsBtcMetricsError = false;
                IsBtcMetricsLoading = false;

                StackVelocityChartData.RefreshChart(data);
                IsStackVelocityEmpty = data.Months.Count == 0;
                IsStackVelocityError = false;
                IsStackVelocityLoading = false;
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching BTC denominated metrics");
            await RunOnUiThread(() =>
            {
                IsBtcMetricsEmpty = false;
                IsBtcMetricsError = true;
                IsBtcMetricsLoading = false;

                IsStackVelocityEmpty = false;
                IsStackVelocityError = true;
                IsStackVelocityLoading = false;
            });
        }
    }

    protected virtual async Task RunOnUiThread(Action action)
    {
        await Dispatcher.UIThread.InvokeAsync(action);
    }

    protected virtual void PostOnUiThread(Action action)
    {
        if (Application.Current is not null && !Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(action);
        }
        else
        {
            action();
        }
    }

    private async Task FetchLoanReportsAsync()
    {
        try
        {
            var data = await _queryDispatcher.DispatchAsync(new GetLoanReportsQuery
            {
                From = DateOnly.FromDateTime(FilterRange.Start),
                To = DateOnly.FromDateTime(FilterRange.End),
                CustomBtcPriceUsd = _customBtcPriceState.CustomBtcPriceUsd
            });

            await RunOnUiThread(() =>
            {
                IsLoanReportsVisible = data.HasActiveLoans;

                if (data.HasActiveLoans)
                {
                    LoanCostChartData.RefreshChart(data);
                    LiquidationDistanceChartData.RefreshChart(data);
                }

                IsLoanReportsEmpty = data.CostMonths.Count == 0;
                IsLoanReportsError = false;
                IsLoanReportsLoading = false;
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching loan reports");
            await RunOnUiThread(() =>
            {
                IsLoanReportsVisible = false;
                IsLoanReportsEmpty = false;
                IsLoanReportsError = true;
                IsLoanReportsLoading = false;
            });
        }
    }

    private async Task FetchWealthOverviewAsync(IReportDataProvider provider)
    {
        try
        {
            var wealthOverviewData = await _wealthOverviewReport.GetAsync(
                SelectedWealthOverviewPeriod,
                FiatCurrency.GetFromCode(_currencySettings.MainFiatCurrency),
                provider,
                SelectedWealthOverviewMaxElements);

            await RunOnUiThread(() =>
            {
                WealthOverviewChartData.RefreshChart(wealthOverviewData);
                IsWealthOverviewLoading = false;
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching wealth overview");
            await RunOnUiThread(() => { IsWealthOverviewLoading = false; });
        }
    }

    partial void OnSelectedWealthOverviewPeriodChanged(WealthOverviewPeriod value)
    {
        if (!_ready) return;

        IsWealthOverviewLoading = true;
        FetchWealthOverviewWithProviderAsync().FireAndForgetSafeAsync(_runner, _logger);
    }

    partial void OnSelectedWealthOverviewMaxElementsChanged(int value)
    {
        if (!_ready) return;

        IsWealthOverviewLoading = true;
        FetchWealthOverviewWithProviderAsync().FireAndForgetSafeAsync(_runner, _logger);
    }

    private async Task FetchWealthOverviewWithProviderAsync()
    {
        var provider = await GetOrCreateProviderAsync();
        await FetchWealthOverviewAsync(provider);
    }

    public override MainViewTabNames TabName => MainViewTabNames.ReportsPageContent;

    public override Task RefreshAsync() => ReloadDataAndFetchAllReportsAsync();

    public record SelectItem(string Id, string Name);

    #region Event Handlers

    private void OnSecureModeStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(IsSecureModeEnabled));
    }

    private void OnAccountsTotalStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AccountsTotalState.CurrentWealth))
        {
            PostOnUiThread(ScheduleLiveKpiRefresh);
        }
    }

    private void OnRatesStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(RatesState.BitcoinPrice) or nameof(RatesState.FiatRates))
        {
            if (!IsCustomPriceActive)
            {
                PostOnUiThread(ScheduleLiveKpiRefresh);
            }
        }
    }

    private void ScheduleLiveKpiRefresh()
    {
        CancellationToken ct;
        lock (_debounceLock)
        {
            if (!_isTabActive)
            {
                _liveRefreshDebounceCts?.Cancel();
                _liveRefreshDebounceCts?.Dispose();
                _liveRefreshDebounceCts = null;
                _isLiveKpiStale = true;
                return;
            }

            _liveRefreshDebounceCts?.Cancel();
            _liveRefreshDebounceCts?.Dispose();
            _liveRefreshDebounceCts = new CancellationTokenSource();
            ct = _liveRefreshDebounceCts.Token;
        }

        _ = DebounceLiveKpiRefreshAsync(ct);
    }

    private async Task DebounceLiveKpiRefreshAsync(CancellationToken ct)
    {
        try
        {
            if (LiveRefreshDebounceDelayMs > 0)
            {
                await Task.Delay(LiveRefreshDebounceDelayMs, ct);
            }

            if (ct.IsCancellationRequested)
                return;

            await RefreshLiveKpiPanelsAsync();
        }
        catch (OperationCanceledException)
        {
            // Coalesced by a newer tick or deactivated/disposed
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during debounced live KPI refresh");
        }
    }

    private async Task RefreshLiveKpiPanelsAsync()
    {
        await RunOnUiThread(() =>
        {
            if (!IsCustomPriceActive)
            {
                UpdateCurrentBtcPriceFormatted();
            }

            _wealthPanel.Refresh();
            _btcStackPanel.Refresh();
            _simulatedPricesPanel.Refresh();
        });

        await RefreshAssetDependentPanelsAsync();

        if (_allTimeHighBaseline is not null)
        {
            var liveAth = _allTimeHighReport.ApplyLiveWealth(
                _allTimeHighBaseline,
                _accountsTotalState.CurrentWealth.NetWorthInMainFiatCurrency,
                _clock.GetCurrentLocalDate());
            if (liveAth is not null)
            {
                var fiatCurrency = FiatCurrency.GetFromCode(_currencySettings.MainFiatCurrency);
                var dashboardData = BuildAllTimeHighDashboardData(liveAth, fiatCurrency);
                await RunOnUiThread(() =>
                {
                    AllTimeHighData = dashboardData;
                    IsAllTimeHighLoading = false;
                });
            }
        }

        if (_statisticsBaseline is not null)
        {
            var liveStats = _statisticsReport.WithCurrentWealth(
                _statisticsBaseline,
                _accountsTotalState.CurrentWealth.AllWealthInMainFiatCurrency);
            if (liveStats is not null)
            {
                var fiatCurrency = FiatCurrency.GetFromCode(_currencySettings.MainFiatCurrency);
                var dashboardData = BuildStatisticsDashboardData(liveStats, fiatCurrency);
                await RunOnUiThread(() =>
                {
                    StatisticsData = dashboardData;
                    IsStatisticsLoading = false;
                });
            }
        }
    }

    private void OnWealthPanelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DashboardPanelViewModel.Data))
            WealthData = _wealthPanel.Data;
        else if (e.PropertyName == nameof(DashboardPanelViewModel.IsLoading))
            IsWealthLoading = _wealthPanel.IsLoading;
    }

    private void OnBtcStackPanelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DashboardPanelViewModel.Data))
            BtcStackData = _btcStackPanel.Data;
        else if (e.PropertyName == nameof(DashboardPanelViewModel.IsLoading))
            IsBtcStackLoading = _btcStackPanel.IsLoading;
    }

    private void OnSimulatedPricesPanelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DashboardPanelViewModel.Data))
            SimulatedPricesData = _simulatedPricesPanel.Data with { ConfigureCommand = OpenSimulatedPricesConfigCommand };
        else if (e.PropertyName == nameof(DashboardPanelViewModel.IsLoading))
            IsSimulatedPricesLoading = _simulatedPricesPanel.IsLoading;
    }

    private void OnIndicatorsPanelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DashboardPanelViewModel.Data))
            IndicatorsData = _indicatorsPanel.Data;
        else if (e.PropertyName == nameof(DashboardPanelViewModel.IsLoading))
            IsIndicatorsLoading = _indicatorsPanel.IsLoading;
    }

    private void OnLeveragePanelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DashboardPanelViewModel.Data))
            LeveragePositionsData = _leveragePanel.Data;
        else if (e.PropertyName == nameof(DashboardPanelViewModel.IsLoading))
            IsLeveragePositionsLoading = _leveragePanel.IsLoading;
        else if (e.PropertyName == nameof(DashboardPanelViewModel.IsVisible))
            IsLeveragePositionsVisible = _leveragePanel.IsVisible;
    }

    private void OnBtcLoansPanelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DashboardPanelViewModel.Data))
            BtcLoansData = _btcLoansPanel.Data;
        else if (e.PropertyName == nameof(DashboardPanelViewModel.IsLoading))
            IsBtcLoansLoading = _btcLoansPanel.IsLoading;
        else if (e.PropertyName == nameof(DashboardPanelViewModel.IsVisible))
            IsBtcLoansVisible = _btcLoansPanel.IsVisible;
    }

    private void OnBurnRatePanelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DashboardPanelViewModel.Data))
            BurnRateData = _burnRatePanel.Data;
        else if (e.PropertyName == nameof(DashboardPanelViewModel.IsLoading))
            IsBurnRateLoading = _burnRatePanel.IsLoading;
        else if (e.PropertyName == nameof(DashboardPanelViewModel.IsVisible))
            IsBurnRateVisible = _burnRatePanel.IsVisible;
    }

    #endregion

    public void Dispose()
    {
        lock (_debounceLock)
        {
            _liveRefreshDebounceCts?.Cancel();
            _liveRefreshDebounceCts?.Dispose();
            _liveRefreshDebounceCts = null;
        }

        _filterDebounceTokenSource?.Cancel();
        _filterDebounceTokenSource?.Dispose();

        SelectedAccounts.CollectionChanged -= OnSelectedFiltersChanged;
        SelectedCategories.CollectionChanged -= OnSelectedFiltersChanged;

        // Unsubscribe from PropertyChanged events
        _secureModeState.PropertyChanged -= OnSecureModeStatePropertyChanged;
        _accountsTotalState.PropertyChanged -= OnAccountsTotalStatePropertyChanged;
        _ratesState.PropertyChanged -= OnRatesStatePropertyChanged;
        _wealthPanel.PropertyChanged -= OnWealthPanelPropertyChanged;
        _btcStackPanel.PropertyChanged -= OnBtcStackPanelPropertyChanged;
        _simulatedPricesPanel.PropertyChanged -= OnSimulatedPricesPanelPropertyChanged;
        _indicatorsPanel.PropertyChanged -= OnIndicatorsPanelPropertyChanged;
        _leveragePanel.PropertyChanged -= OnLeveragePanelPropertyChanged;
        _btcLoansPanel.PropertyChanged -= OnBtcLoansPanelPropertyChanged;
        _burnRatePanel.PropertyChanged -= OnBurnRatePanelPropertyChanged;

        WeakReferenceMessenger.Default.Unregister<SettingsChangedMessage>(this);
        WeakReferenceMessenger.Default.Unregister<AssetSummaryUpdatedMessage>(this);
        WeakReferenceMessenger.Default.Unregister<IndicatorsUpdatedMessage>(this);

        ExpensesByCategoryChartData.Dispose();
        IncomeByCategoryChartData.Dispose();
        FixedVsVariableChartData.Dispose();
        BtcDenominatedMetricsChartData.Dispose();
        StackVelocityChartData.Dispose();
        LoanCostChartData.Dispose();
        LiquidationDistanceChartData.Dispose();
        WealthOverviewChartData.Dispose();

        // Clear the provider on dispose
        _cachedProvider = null;
    }
}
