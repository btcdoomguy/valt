using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Queries;
using Valt.App.Modules.Alerts.DTOs;
using Valt.App.Modules.Alerts.Queries.GetActiveAlerts;
using Valt.App.Modules.Goals.Commands.MaterializeRecurringGoals;
using Valt.Core.Common;
using Valt.Core.Kernel.Abstractions.Time;
using Valt.Infra.Kernel.BackgroundJobs;
using Valt.Infra.Modules.Goals.Services;
using Valt.Infra.Services.CsvExport;
using Valt.Infra.Settings;
using Valt.UI.Base;
using Valt.UI.Lang;
using Valt.UI.Services;
using Valt.UI.Services.BitcoinQuotes;
using Valt.UI.Services.LocalStorage;
using Valt.UI.Services.MessageBoxes;
using Valt.UI.State;
using Valt.UI.State.Events;
using Valt.UI.UserControls;
using Valt.UI.Views.Main.Controls;
using Valt.UI.Views.Main.Modals.Alerts;
using Valt.UI.Views.Main.Modals.InitialSelection;
using Valt.UI.Views.Main.Modals.InputPassword;
using Valt.UI.Views.Main.Tabs.Transactions;
using Valt.Infra.Mcp.Notifications;
using Valt.Infra.Mcp.Server;

namespace Valt.UI.Views.Main;

public partial class MainViewModel : ValtViewModel, IDisposable
{
    private readonly IPageFactory _pageFactory;
    private readonly IModalLauncher _modalLauncher;
    private readonly IDatabaseLifecycleService _dbLifecycle;
    private readonly CurrencySettings _currencySettings;
    private readonly BackgroundJobManager? _backgroundJobManager;
    private readonly LiveRatesViewModel _liveRatesViewModel = null!;
    private readonly LiveRateState _liveRateState = null!;
    private readonly UpdateIndicatorViewModel _updateIndicatorViewModel;
    private readonly ICsvExportService _csvExportService = null!;
    private readonly IClock _clock = null!;
    private readonly ILogger<MainViewModel> _logger = null!;
    private readonly SecureModeState _secureModeState = null!;
    private readonly McpServerService _mcpServerService = null!;
    private readonly McpServerState _mcpServerState = null!;
    private readonly DisplaySettings _displaySettings = null!;
    private readonly TabRefreshState _tabRefreshState = null!;
    private readonly ILocalStorageService _localStorageService = null!;
    private readonly AccountsTotalState _accountsTotalState = null!;
    private readonly FilterState _filterState = null!;
    private readonly IBitcoinQuoteProvider _bitcoinQuoteProvider;
    private readonly ICommandDispatcher? _commandDispatcher;
    private readonly IQueryDispatcher? _queryDispatcher;
    private readonly Lock _alertRefreshLock = new();
    private CancellationTokenSource? _alertRefreshCts;
    private Timer? _quoteRotationTimer;
    private int _currentQuoteIndex = -1;
    private volatile bool _disposed;

    public static readonly TimeSpan QuoteRotationInterval = TimeSpan.FromMinutes(5);

    public Window? Window { get; set; }

    [ObservableProperty] private bool _hasDatabaseOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveAlerts))]
    [NotifyPropertyChangedFor(nameof(ActiveAlertBadgeText))]
    [NotifyPropertyChangedFor(nameof(AlertsTooltip))]
    private int _activeAlertCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCriticalAlert))]
    [NotifyPropertyChangedFor(nameof(IsWarningAlert))]
    [NotifyPropertyChangedFor(nameof(IsInfoAlert))]
    private AlertSeverity? _highestAlertSeverity;

    public bool HasActiveAlerts => ActiveAlertCount > 0;
    public string ActiveAlertBadgeText => ActiveAlertCount > 99 ? "99+" : ActiveAlertCount.ToString();
    public string AlertsTooltip => ActiveAlertCount == 0
        ? language.Main_Alerts_Tooltip_Empty
        : string.Format(language.Main_Alerts_Tooltip_Count, ActiveAlertCount);
    public bool IsCriticalAlert => HighestAlertSeverity == AlertSeverity.Critical;
    public bool IsWarningAlert => HighestAlertSeverity == AlertSeverity.Warning;
    public bool IsInfoAlert => HighestAlertSeverity == AlertSeverity.Info;
    
    public bool ShowUsdFiatLabels => _currencySettings.MainFiatCurrency != FiatCurrency.Usd.Code;

    public GridLength LayoutCustomTitleBarRowHeight => RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
        ? new GridLength(30)
        : new GridLength(0);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTransactionButtonSelected))]
    [NotifyPropertyChangedFor(nameof(IsReportButtonSelected))]
    [NotifyPropertyChangedFor(nameof(IsAvgPriceButtonSelected))]
    [NotifyPropertyChangedFor(nameof(IsAssetsButtonSelected))]
    private ValtTabViewModel? _selectedTabComponent;

    public bool IsTransactionButtonSelected =>
        SelectedTabComponent?.TabName == MainViewTabNames.TransactionsPageContent;

    public bool IsReportButtonSelected =>
        SelectedTabComponent?.TabName == MainViewTabNames.ReportsPageContent;

    public bool IsAvgPriceButtonSelected =>
        SelectedTabComponent?.TabName == MainViewTabNames.AvgPricePageContent;

    public bool IsAssetsButtonSelected =>
        SelectedTabComponent?.TabName == MainViewTabNames.AssetsPageContent;

    [ObservableProperty] private string _statusDisplay = string.Empty;
    [ObservableProperty] private string _currentQuote = string.Empty;

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _loadingMessage = string.Empty;

    [ObservableProperty] private bool _showPepe;
    [ObservableProperty] private bool _crashing;
    [ObservableProperty] private bool _pumping;
    [ObservableProperty] private bool _up;
    [ObservableProperty] private bool _down;
    [ObservableProperty]
    private Bitmap? _pepeMoodImage;

    [ObservableProperty] private bool _isOffline;

    public LiveRatesViewModel LiveRatesViewModel => _liveRatesViewModel;
    public UpdateIndicatorViewModel UpdateIndicator => _updateIndicatorViewModel;
    public AvaloniaList<JobInfo> Jobs { get; set; } = new();

    public string SecureModeIcon => _secureModeState?.IsEnabled == true ? "\xE897" : "\xE898";

    // MCP Server status properties
    public bool IsMcpFeatureEnabled => _localStorageService?.LoadMcpServerEnabled() == true;
    public bool IsMcpServerRunning => _mcpServerState?.IsRunning == true;
    public bool IsMcpServerError => _mcpServerState?.ErrorMessage != null;
    public bool IsMcpProcessing => _mcpServerState?.IsProcessing == true;

    public string McpServerTooltip
    {
        get
        {
            if (_mcpServerState?.ErrorMessage != null)
                return string.Format(language.McpServer_ErrorTooltip, _mcpServerState.ErrorMessage);
            if (_mcpServerState?.IsRunning == true)
                return string.Format(language.McpServer_RunningTooltip, _mcpServerState.ServerUrl);
            return language.McpServer_StoppedTooltip;
        }
    }

    public TabRefreshState TabRefreshState => _tabRefreshState;

    #region Event subscribers

    private void LocalDatabaseOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        HasDatabaseOpen = _dbLifecycle is not null; // Simplified: service manages DB state
    }

    private void McpServerStateOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(IsMcpServerRunning));
        OnPropertyChanged(nameof(IsMcpServerError));
        OnPropertyChanged(nameof(IsMcpProcessing));
        OnPropertyChanged(nameof(McpServerTooltip));
    }

    #endregion

    /// <summary>
    /// Design-time constructor
    /// </summary>
    public MainViewModel()
    {
        _pageFactory = new DesignTimePageFactory();
        _modalLauncher = new DesignTimeModalLauncher();
        _dbLifecycle = null!;
        _currencySettings = new CurrencySettings(null!, null!);
        _updateIndicatorViewModel = new UpdateIndicatorViewModel();
        _bitcoinQuoteProvider = new BitcoinQuoteProvider();

        HasDatabaseOpen = true;
        _currencySettings.MainFiatCurrency = FiatCurrency.Brl.Code;
        SelectedTabComponent = _pageFactory.Create(MainViewTabNames.TransactionsPageContent);
        IsOffline = true;
        _currentQuoteIndex = 0;
        CurrentQuote = _bitcoinQuoteProvider.FormatQuote(0);
    }

    public MainViewModel(IPageFactory pageFactory,
        IModalLauncher modalLauncher,
        IDatabaseLifecycleService dbLifecycle,
        CurrencySettings currencySettings,
        BackgroundJobManager backgroundJobManager,
        LiveRatesViewModel liveRatesViewModel,
        UpdateIndicatorViewModel updateIndicatorViewModel,
        LiveRateState liveRateState,
        ICsvExportService csvExportService,
        IClock clock,
        ILogger<MainViewModel> logger,
        SecureModeState secureModeState,
        McpServerService mcpServerService,
        McpServerState mcpServerState,
        DisplaySettings displaySettings,
        TabRefreshState tabRefreshState,
        ILocalStorageService localStorageService,
        AccountsTotalState accountsTotalState,
        FilterState filterState,
        IBitcoinQuoteProvider? bitcoinQuoteProvider = null,
        ICommandDispatcher? commandDispatcher = null,
        IQueryDispatcher? queryDispatcher = null)
    {
        _pageFactory = pageFactory;
        _modalLauncher = modalLauncher;
        _dbLifecycle = dbLifecycle;
        _currencySettings = currencySettings;
        _backgroundJobManager = backgroundJobManager;
        _liveRatesViewModel = liveRatesViewModel;
        _updateIndicatorViewModel = updateIndicatorViewModel;
        _liveRateState = liveRateState;
        _csvExportService = csvExportService;
        _clock = clock;
        _logger = logger;
        _secureModeState = secureModeState;
        _mcpServerService = mcpServerService;
        _mcpServerState = mcpServerState;
        _displaySettings = displaySettings;
        _tabRefreshState = tabRefreshState;
        _localStorageService = localStorageService;
        _accountsTotalState = accountsTotalState;
        _filterState = filterState;
        _bitcoinQuoteProvider = bitcoinQuoteProvider ?? new BitcoinQuoteProvider();
        _commandDispatcher = commandDispatcher;
        _queryDispatcher = queryDispatcher;

        _mcpServerState.PropertyChanged += McpServerStateOnPropertyChanged;
        
        Jobs = new AvaloniaList<JobInfo>(_backgroundJobManager.GetJobInfos());
        foreach (var job in Jobs)
            job.PropertyChanged += JobOnPropertyChanged;
        
        WeakReferenceMessenger.Default.Register<LivePriceUpdated>(this, (recipient, message) =>
        {
            UpdatePepeFromLiveRate();
            IsOffline = _liveRateState.IsOffline;
            ScheduleAlertRefresh();
        });

        WeakReferenceMessenger.Default.Register<SettingsChangedMessage>(this, (recipient, message) =>
        {
            if (message.PropertyName == nameof(DisplaySettings.AlwaysShowPepe))
            {
                UpdatePepeFromLiveRate();
            }
            ScheduleAlertRefresh();
        });

        WeakReferenceMessenger.Default.Register<McpDataChangedNotification>(this, (recipient, message) =>
        {
            _tabRefreshState.SetAllNeedRefresh();
            ScheduleAlertRefresh();
        });

        WeakReferenceMessenger.Default.Register<RatesUpdated>(this, (_, _) => ScheduleAlertRefresh());
        WeakReferenceMessenger.Default.Register<LoanStateUpdatedMessage>(this, (_, _) => ScheduleAlertRefresh());
        WeakReferenceMessenger.Default.Register<AssetSummaryUpdatedMessage>(this, (_, _) => ScheduleAlertRefresh());
        WeakReferenceMessenger.Default.Register<SecureModeChanged>(this, (_, _) => ScheduleAlertRefresh());
        WeakReferenceMessenger.Default.Register<TransactionListChanged>(this, (_, _) => ScheduleAlertRefresh());
        WeakReferenceMessenger.Default.Register<GoalListChanged>(this, (_, _) => ScheduleAlertRefresh());
        WeakReferenceMessenger.Default.Register<GoalProgressUpdated>(this, (_, _) => ScheduleAlertRefresh());

        WeakReferenceMessenger.Default.Register<McpFeatureEnabledChanged>(this, async (recipient, message) =>
        {
            OnPropertyChanged(nameof(IsMcpFeatureEnabled));

            // Stop MCP server if feature is disabled and server is running
            if (!message.Enabled && _mcpServerState.IsRunning)
            {
                await _mcpServerService.StopAsync();
            }
        });

        WeakReferenceMessenger.Default.Register<CultureChangedMessage>(this, (recipient, message) =>
        {
            RefreshCurrentQuote();
        });

        RotateQuote();
        _quoteRotationTimer = new Timer(_ => OnQuoteRotationTick(), null, QuoteRotationInterval, QuoteRotationInterval);
    }

    [RelayCommand]
    private void NextQuote()
    {
        RotateQuote();
        if (!_disposed)
        {
            _quoteRotationTimer?.Change(QuoteRotationInterval, QuoteRotationInterval);
        }
    }

    public void RotateQuote()
    {
        _currentQuoteIndex = _bitcoinQuoteProvider.PickNextIndex(_currentQuoteIndex >= 0 ? _currentQuoteIndex : null);
        CurrentQuote = _bitcoinQuoteProvider.FormatQuote(_currentQuoteIndex);
    }

    public void RefreshCurrentQuote()
    {
        if (_currentQuoteIndex >= 0)
        {
            CurrentQuote = _bitcoinQuoteProvider.FormatQuote(_currentQuoteIndex);
        }
    }

    private void OnQuoteRotationTick()
    {
        if (_disposed)
            return;

        Dispatcher.UIThread.Post(() =>
        {
            if (!_disposed)
                RotateQuote();
        });
    }

    [RelayCommand]
    private async Task SetTab(MainViewTabNames tab)
    {
        var needsRefresh = _tabRefreshState.NeedsRefresh(tab);
        SelectedTabComponent = _pageFactory.Create(tab);

        if (needsRefresh && SelectedTabComponent is not null)
        {
            await SelectedTabComponent.RefreshAsync();
            _tabRefreshState.ClearRefresh(tab);
        }
    }

    [RelayCommand]
    private async Task OpenPriceHistory()
    {
        await _modalLauncher.ShowAsync(ApplicationModalNames.PriceHistory, Window!);
    }

    [RelayCommand]
    private async Task ToggleSecureMode()
    {
        // If leaving secure mode, require password verification
        if (_secureModeState.IsEnabled)
        {
            var result = await _modalLauncher.ShowAsync<InputPasswordViewModel, InputPasswordViewModel.Response?>(
                ApplicationModalNames.InputPassword,
                Window!,
                vm => vm.HideSecureModeCheckbox = true);

            if (result?.Password is null)
                return;

            // Verify password before allowing to leave secure mode
            if (!_secureModeState.VerifyPassword(result.Password))
            {
                await MessageBoxHelper.ShowErrorAsync(language.Error, language.Error_InvalidPassword, Window!);
                return;
            }
        }

        _secureModeState.IsEnabled = !_secureModeState.IsEnabled;
        OnPropertyChanged(nameof(SecureModeIcon));
    }

    [RelayCommand]
    private async Task ToggleMcpServer()
    {
        await _mcpServerService.ToggleAsync(_displaySettings.McpServerPort);
    }

    [RelayCommand]
    private async Task ManageCategories()
    {
        await _modalLauncher.ShowAsync(ApplicationModalNames.ManageCategories, Window!);
    }

    [RelayCommand]
    private async Task ManageSettings()
    {
        await _modalLauncher.ShowAsync(ApplicationModalNames.Settings, Window!);
        await RefreshActiveAlertsAsync();
    }

    [RelayCommand]
    private async Task OpenAlerts()
    {
        var result = await _modalLauncher.ShowAsync<AlertsViewModel, AlertsViewModel.Response?>(
            ApplicationModalNames.Alerts,
            Window!);
        await RefreshActiveAlertsAsync();

        if (result?.SelectedAlert is { } selectedAlert)
        {
            await NavigateToAlertTargetAsync(selectedAlert);
        }
    }

    public async Task NavigateToAlertTargetAsync(AlertDTO alert)
    {
        MainViewTabNames? targetTab = alert.TargetTab switch
        {
            "Assets" => MainViewTabNames.AssetsPageContent,
            "Transactions" => MainViewTabNames.TransactionsPageContent,
            _ => null
        };

        if (targetTab is null)
            return;

        await SetTab(targetTab.Value);
        WeakReferenceMessenger.Default.Send(
            new NavigateToAlertTargetMessage(alert.Category, alert.TargetEntityId));
    }

    [RelayCommand]
    private async Task OpenImportWizard()
    {
        await _modalLauncher.ShowAsync(ApplicationModalNames.ImportWizard, Window!);
    }

    [RelayCommand]
    private async Task ExportTransactions()
    {
        if (Window is null) return;

        var options = new FilePickerSaveOptions
        {
            Title = "Export Transactions",
            SuggestedFileName = "valt-transactions.csv",
            FileTypeChoices =
            [
                new FilePickerFileType("CSV Files") { Patterns = ["*.csv"] }
            ]
        };

        var result = await Window.StorageProvider.SaveFilePickerAsync(options);
        if (result is null) return;

        var csv = await _csvExportService.ExportTransactionsAsync();
        await File.WriteAllTextAsync(result.Path.LocalPath, csv);
    }

    [RelayCommand]
    private async Task CloseDatabase()
    {
        // 1. Clear the selected tab first to stop ViewModels from fetching data
        SelectedTabComponent = null;

        // 2. Give UI thread time to process the tab removal
        await Task.Delay(100);

        // 3. Stop MCP server (depends on database)
        if (_mcpServerService is not null && _mcpServerState.IsRunning)
        {
            await _mcpServerService.StopAsync();
        }

        // 4. Stop all background jobs and close databases
        await _dbLifecycle.CloseDatabasesAsync();

        // 5. Reset all UI state
        _accountsTotalState.Reset();
        _filterState.Reset();
        _secureModeState.Reset();
        _tabRefreshState.ClearAll();

        // 6. Cancel in-flight alert refresh and update UI
        lock (_alertRefreshLock)
        {
            _alertRefreshCts?.Cancel();
            _alertRefreshCts?.Dispose();
            _alertRefreshCts = null;
        }

        HasDatabaseOpen = false;
        ActiveAlertCount = 0;
        HighestAlertSeverity = null;
        OnPropertyChanged(nameof(SecureModeIcon));

        // 7. Navigate back to initial selection modal
        await OpenInitialSelectionModal();
    }

    [RelayCommand]
    private async Task About()
    {
        await _modalLauncher.ShowAsync(ApplicationModalNames.About, Window!);
    }

    [RelayCommand]
    private async Task OpenConversionCalculator()
    {
        await _modalLauncher.ShowAsync(ApplicationModalNames.ConversionCalculator, Window!);
    }

    [RelayCommand]
    private async Task OpenLeverageSimulator()
    {
        await _modalLauncher.ShowAsync(ApplicationModalNames.LeverageSimulator, Window!);
    }

    [RelayCommand]
    private async Task OpenBtcLoanSimulator()
    {
        await _modalLauncher.ShowAsync(ApplicationModalNames.BtcLoanSimulator, Window!);
    }

    [RelayCommand]
    private async Task OpenSpendingEvolution()
    {
        await _modalLauncher.ShowAsync(ApplicationModalNames.SpendingEvolution, Window!);
    }

    [RelayCommand]
    private void HowToUse()
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "https://btcdoomguy.github.io/valt-docs/",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error opening User Guide URL");
        }
    }

    [RelayCommand]
    private Task SendF2()
    {
        if (SelectedTabComponent?.TabName == MainViewTabNames.TransactionsPageContent)
            WeakReferenceMessenger.Default.Send(new AddTransactionRequested());
        else if (SelectedTabComponent?.TabName == MainViewTabNames.AvgPricePageContent)
            WeakReferenceMessenger.Default.Send(new AddAvgPriceLineRequested());
        else if (SelectedTabComponent?.TabName == MainViewTabNames.AssetsPageContent)
            WeakReferenceMessenger.Default.Send(new AddAssetRequested());

        return Task.CompletedTask;
    }

    public async Task OpenTipsModalIfNeededAsync()
    {
        if (!_localStorageService.LoadShowTipsOnStartup())
            return;

        await ShowTipsAsync();
    }

    [RelayCommand]
    private async Task ShowTips()
    {
        await ShowTipsAsync();
    }

    private async Task ShowTipsAsync()
    {
        await _modalLauncher.ShowAsync(ApplicationModalNames.Tips, Window!);
    }

    public async Task OpenInitialSelectionModal()
    {
        var appLifetime =
            Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;

        var openedFile = false;
        while (!openedFile)
        {
            var result = await _modalLauncher.ShowAsync<InitialSelectionViewModel, InitialSelectionViewModel.Response?>(
                ApplicationModalNames.InitialSelection,
                Window!);
            Window?.Activate();

            if (result is null || string.IsNullOrEmpty(result.File))
            {
                appLifetime!.Shutdown();
                return;
            }

            var openResult = await _dbLifecycle.OpenLocalDatabaseAsync(result.File, result.Password);
            if (!openResult.Success)
            {
                await MessageBoxHelper.ShowErrorAsync(language.Error,
                    string.Format(language.ValtFile_Error, openResult.ErrorMessage),
                    Window!);
                continue;
            }

            // Check database version compatibility before proceeding
            if (!result.IsNew)
            {
                var compatibility = _dbLifecycle.CheckCompatibility();
                if (!compatibility.IsCompatible)
                {
                    await MessageBoxHelper.ShowErrorAsync(language.Error,
                        string.Format(language.Error_IncompatibleVersion,
                            compatibility.RequiredVersion,
                            compatibility.CurrentVersion),
                        Window!);
                    _dbLifecycle.CloseLocalDatabase();
                    continue;
                }
            }

            if (result.IsNew)
            {
                await _dbLifecycle.InitializeNewDatabaseAsync(result.InitialDataLanguage, result.SelectedCurrencies.ToArray());
            }

            await _dbLifecycle.MigrateAsync();

            if (_commandDispatcher is not null)
            {
                var materializeResult = await _commandDispatcher.DispatchAsync(new MaterializeRecurringGoalsCommand());
                if (materializeResult.IsFailure)
                {
                    _logger.LogWarning("Failed to materialize recurring goals: {Error}", materializeResult.Error?.Message);
                }
            }

            LoadingMessage = language.Loading_PriceDatabase;
            IsLoading = true;

            using var priceDbCts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var priceDbResult = await Task.Run(() =>
                _dbLifecycle.InitializePriceDatabaseAsync(priceDbCts.Token));

            if (!priceDbResult.Success)
            {
                _logger.LogWarning("Price database initialization failed, continuing with stale/cached data");
            }

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                LoadingMessage = language.Loading_LoadingTransactions;
                SelectedTabComponent = _pageFactory.Create(MainViewTabNames.TransactionsPageContent);
            });

            if (SelectedTabComponent is not null)
            {
                await SelectedTabComponent.RefreshAsync();
            }

            openedFile = true;
            HasDatabaseOpen = true;
            await RefreshActiveAlertsAsync();

            // Initialize filter state with current date for the new database
            _filterState.MainDate = DateTime.Now;

            await _dbLifecycle.StartValtDatabaseJobsAsync();

            IsLoading = false;
            LoadingMessage = string.Empty;

            // Store the password hash for secure mode verification
            _secureModeState.SetPassword(result.Password);

            // Initialize secure mode state based on user preference from login
            _secureModeState.IsEnabled = result.StartInSecureMode;
            OnPropertyChanged(nameof(SecureModeIcon));

            // Schedule an early asset price refresh to update stale prices from the previous session.
            // The regular interval is 5 minutes, so this ensures totals are up-to-date shortly after startup.
            _ = Task.Run(async () =>
            {
                await Task.Delay(TimeSpan.FromSeconds(5));
                _dbLifecycle.TriggerJobManually(BackgroundJobSystemNames.AssetPriceUpdater);
            });

            // Check for updates (fire and forget - don't block startup)
            _ = CheckForUpdatesAsync();
        }
    }

    private async Task CheckForUpdatesAsync()
    {
        try
        {
            _updateIndicatorViewModel.SetOwnerWindow(Window!);
            await _updateIndicatorViewModel.CheckForUpdateAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to check for updates");
        }
    }

    [RelayCommand]
    private async Task OpenStatusDisplay()
    {
        await _modalLauncher.ShowAsync(ApplicationModalNames.StatusDisplay, Window!);
    }
    
    private void JobOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Single-pass to determine job states instead of multiple All()/Any() calls
        var hasOk = false;
        var hasRunning = false;
        var allOk = true;
        var allError = true;

        foreach (var job in Jobs)
        {
            switch (job.State)
            {
                case BackgroundJobState.Ok:
                    hasOk = true;
                    allError = false;
                    break;
                case BackgroundJobState.Error:
                    allOk = false;
                    break;
                case BackgroundJobState.Running:
                    hasRunning = true;
                    allOk = false;
                    allError = false;
                    break;
                default:
                    allOk = false;
                    allError = false;
                    break;
            }
        }

        if (allOk && Jobs.Count > 0)
        {
            StatusDisplay = "Status: OK";
            return;
        }

        if (allError && Jobs.Count > 0)
        {
            StatusDisplay = "Status: Error";
            return;
        }

        if (hasRunning)
        {
            StatusDisplay = "Status: Running";
            return;
        }

        if (hasOk)
        {
            StatusDisplay = "Status: Unstable";
        }
    }

    public async Task OnClosingAsync()
    {
        if (_mcpServerService is not null)
        {
            await _mcpServerService.StopAsync();
        }

        await _dbLifecycle.CloseDatabasesAsync();
    }
    
    public static string? ResolvePepeAssetName(decimal currentPrice, decimal? previousPrice, bool alwaysShowPepe)
    {
        if (!previousPrice.HasValue || previousPrice.Value <= 0m || currentPrice <= 0m)
            return null;

        var ratio = currentPrice / previousPrice.Value;

        if (ratio <= 0.95m)
            return "veryunhappy.webp";
        if (ratio <= 0.97m)
            return "unhappy.webp";
        if (ratio >= 1.05m)
            return "veryhappy.webp";
        if (ratio >= 1.03m)
            return "happy.webp";

        if (!alwaysShowPepe)
            return null;

        return ratio <= 1.0m ? "bored.webp" : "relaxed.webp";
    }

    private void UpdatePepeFromLiveRate()
    {
        var hasValidPrice = _liveRateState.PreviousBitcoinPrice.HasValue
            && _liveRateState.PreviousBitcoinPrice.Value > 0m
            && _liveRateState.BitcoinPrice > 0m;

        if (hasValidPrice)
        {
            var percentage = _liveRateState.BitcoinPrice / _liveRateState.PreviousBitcoinPrice!.Value;
            Crashing = percentage <= 0.95m;
            Down = percentage <= 0.97m && !Crashing;
            Pumping = percentage >= 1.05m;
            Up = percentage >= 1.03m && !Pumping;
        }
        else
        {
            Crashing = false;
            Down = false;
            Pumping = false;
            Up = false;
        }

        var assetName = ResolvePepeAssetName(
            _liveRateState.BitcoinPrice,
            _liveRateState.PreviousBitcoinPrice,
            _displaySettings.AlwaysShowPepe);

        UpdatePepeImage(assetName);
    }

    private void UpdatePepeImage(string? assetName)
    {
        var oldImage = PepeMoodImage;

        if (assetName is null)
        {
            ShowPepe = false;
            PepeMoodImage = null;
            oldImage?.Dispose();
            return;
        }

        ShowPepe = true;
        var uri = new Uri($"avares://Valt/Assets/Pepe/{assetName}");
        using var stream = AssetLoader.Open(uri);
        PepeMoodImage = new Bitmap(stream);
        oldImage?.Dispose();
    }

    public void ScheduleAlertRefresh()
    {
        if (_disposed || !HasDatabaseOpen || _queryDispatcher is null)
            return;

        CancellationToken ct;
        lock (_alertRefreshLock)
        {
            if (_disposed)
                return;

            _alertRefreshCts?.Cancel();
            _alertRefreshCts?.Dispose();
            _alertRefreshCts = new CancellationTokenSource();
            ct = _alertRefreshCts.Token;
        }

        _ = DebouncedRefreshAlertsAsync(ct);
    }

    private async Task DebouncedRefreshAlertsAsync(CancellationToken ct)
    {
        try
        {
            await Task.Delay(300, ct);
            if (!ct.IsCancellationRequested && !_disposed && HasDatabaseOpen)
            {
                await RefreshActiveAlertsAsync(ct);
            }
        }
        catch (OperationCanceledException)
        {
            // Debounced
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Failed to refresh active alerts");
        }
    }

    public async Task RefreshActiveAlertsAsync(CancellationToken ct = default)
    {
        if (_disposed || !HasDatabaseOpen || _queryDispatcher is null)
            return;

        var alerts = await _queryDispatcher.DispatchAsync(
            new GetActiveAlertsQuery(IncludeSnoozed: false, IncludeDismissed: false), ct);

        var count = alerts.Count;
        AlertSeverity? highest = count > 0 ? alerts.Max(a => a.Severity) : null;

        void Apply()
        {
            if (_disposed || !HasDatabaseOpen)
                return;

            ActiveAlertCount = count;
            HighestAlertSeverity = highest;
        }

        if (Application.Current is null || Dispatcher.UIThread.CheckAccess())
        {
            Apply();
        }
        else
        {
            Dispatcher.UIThread.Post(Apply);
        }
    }

    public void Dispose()
    {
        _disposed = true;
        _quoteRotationTimer?.Dispose();
        _quoteRotationTimer = null;

        lock (_alertRefreshLock)
        {
            _alertRefreshCts?.Cancel();
            _alertRefreshCts?.Dispose();
            _alertRefreshCts = null;
        }

        // Unregister from WeakReferenceMessenger
        WeakReferenceMessenger.Default.UnregisterAll(this);

        // Unsubscribe from MCP server state PropertyChanged
        if (_mcpServerState is not null)
            _mcpServerState.PropertyChanged -= McpServerStateOnPropertyChanged;

        // Unsubscribe from job PropertyChanged events
        foreach (var job in Jobs)
            job.PropertyChanged -= JobOnPropertyChanged;

        // Dispose the Pepe image
        PepeMoodImage?.Dispose();
        PepeMoodImage = null;
    }
}
