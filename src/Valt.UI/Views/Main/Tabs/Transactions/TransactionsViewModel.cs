using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Collections;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Queries;
using Valt.App.Modules.Budget.Accounts.Commands.ChangeAccountVisibility;
using Valt.App.Modules.Budget.Accounts.Commands.DeleteAccount;
using Valt.App.Modules.Budget.Accounts.Commands.DeleteAccountGroup;
using Valt.App.Modules.Budget.Accounts.Commands.MoveAccountGroup;
using Valt.App.Modules.Budget.Accounts.Commands.MoveAccountToGroup;
using Valt.App.Modules.Budget.Accounts.Queries.GetAccountGroups;
using Valt.App.Modules.Budget.Accounts.Queries.GetAccountSummaries;
using Valt.Core.Common;
using Valt.Core.Kernel.Factories;
using Valt.Core.Modules.Budget.Accounts;
using Valt.Infra.Kernel;
using Valt.Infra.Modules.Budget.Accounts;
using Valt.Infra.Modules.Configuration;
using Valt.Infra.Modules.Currency.Services;
using Valt.Infra.Settings;
using Valt.UI.Base;
using Valt.UI.Helpers;
using Valt.UI.Lang;
using Valt.UI.Services;
using Valt.UI.Services.MessageBoxes;
using Valt.UI.State;
using Valt.UI.Views.Main.Modals.ManageAccount;
using Valt.UI.Views.Main.Modals.ManageAccountGroup;
using Valt.UI.Views.Main.Tabs.Transactions.Models;

namespace Valt.UI.Views.Main.Tabs.Transactions;

public partial class TransactionsViewModel : ValtTabViewModel, IDisposable
{
    // Animation settings - adjust these to change the wealth counter animation speed
    private const int WealthAnimationDurationMs = 1500; // 1.5 seconds
    private const int WealthAnimationIntervalMs = 33;   // ~30fps, smooth enough for counters with half the UI churn

    private readonly IModalFactory? _modalFactory;
    private readonly ICommandDispatcher _commandDispatcher = null!;
    private readonly IQueryDispatcher _queryDispatcher = null!;
    private readonly AccountsTotalState? _accountsTotalState;
    private readonly RatesState _ratesState = null!;
    private readonly CurrencySettings? _currencySettings;
    private readonly DisplaySettings? _displaySettings;
    private readonly AccountDisplayOrderManager? _accountDisplayOrderManager;
    private readonly FilterState? _filterState;
    private readonly ILogger<TransactionsViewModel> _logger = null!;
    private readonly SecureModeState _secureModeState = null!;
    private readonly ICurrencyConversionService _currencyConversionService = null!;
    private readonly IConfigurationManager? _configurationManager;

    //instances of the sub contents
    private readonly TransactionListViewModel _transactionListViewModel = null!;

    // Animation fields for wealth values
    private Timer? _wealthAnimationTimer;
    private DateTime _wealthAnimationStartTime;

    // Raw values for animation (source and target)
    private long _animatedWealthInSats;
    private long _targetWealthInSats;
    private long _startWealthInSats;

    private decimal _animatedWealthInFiat;
    private decimal _targetWealthInFiat;
    private decimal _startWealthInFiat;

    private decimal _animatedAllWealthInFiat;
    private decimal _targetAllWealthInFiat;
    private decimal _startAllWealthInFiat;

    private decimal _animatedWealthInBtcRatio;
    private decimal _targetWealthInBtcRatio;
    private decimal _startWealthInBtcRatio;

    private decimal _animatedAssetsWealth;
    private decimal _targetAssetsWealth;
    private decimal _startAssetsWealth;

    [ObservableProperty] private AvaloniaList<AccountViewModel> _accounts = new();

    /// <summary>
    /// Flat list of items for the accounts ListBox, containing both group headers and accounts.
    /// </summary>
    [ObservableProperty] private AvaloniaList<IAccountListItem> _accountListItems = new();

    /// <summary>
    /// Available groups for the "Move to Group" context menu.
    /// </summary>
    [ObservableProperty] private AvaloniaList<AccountGroupMenuItem> _availableGroups = new();

    [ObservableProperty] private AccountViewModel? _selectedAccount;

    [ObservableProperty] private string _allWealthInSats = "12.34567890";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(DisplayWealthInBtcRatio))]
    private string _wealthInBtcRatio = "65.3%";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(DisplayWealthInSats))]
    private string _wealthInSats = "11.34567890";
    [ObservableProperty] private string _wealthNotInSats = "1.00000000";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(DisplayWealthInFiat))]
    private string _wealthInFiat = "R$ 12.000.000,00";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(DisplayAllWealthInFiat))]
    private string _allWealthInFiat = "R$ 13.000.000,00";

    [ObservableProperty] private bool _isRatesLive = true;
    [ObservableProperty] private FiatCurrency _mainFiatCurrency = FiatCurrency.Brl;

    [ObservableProperty] private ValtViewModel? _subContent;

    public TransactionsViewModel(
        ICommandDispatcher commandDispatcher,
        IQueryDispatcher queryDispatcher,
        IModalFactory modalFactory,
        AccountsTotalState accountsTotalState,
        RatesState ratesState,
        CurrencySettings currencySettings,
        DisplaySettings displaySettings,
        AccountDisplayOrderManager accountDisplayOrderManager,
        FilterState filterState,
        ITransactionTabFactory transactionTabFactory,
        ILogger<TransactionsViewModel> logger,
        SecureModeState secureModeState,
        ICurrencyConversionService currencyConversionService,
        IConfigurationManager configurationManager)
    {
        _commandDispatcher = commandDispatcher;
        _queryDispatcher = queryDispatcher;
        _secureModeState = secureModeState;
        _modalFactory = modalFactory;
        _accountsTotalState = accountsTotalState;
        _ratesState = ratesState;
        _currencySettings = currencySettings;
        _displaySettings = displaySettings;
        _accountDisplayOrderManager = accountDisplayOrderManager;
        _filterState = filterState;
        _logger = logger;
        _currencyConversionService = currencyConversionService;
        _configurationManager = configurationManager;

        _transactionListViewModel = (TransactionListViewModel)transactionTabFactory.Create(TransactionsTabNames.List);

        _accountsTotalState.PropertyChanged += AccountsTotalStateOnPropertyChanged;
        _filterState.PropertyChanged += FilterStateOnPropertyChanged;
        _secureModeState.PropertyChanged += SecureModeStateOnPropertyChanged;

        _ = InitializeAsync();

        MainFiatCurrency = FiatCurrency.GetFromCode(_currencySettings.MainFiatCurrency);

        WeakReferenceMessenger.Default.Register<TransactionListChanged>(this, OnTransactionListChangedReceive);

        WeakReferenceMessenger.Default.Register<SettingsChangedMessage>(this, (recipient, message) =>
        {
            switch (message.PropertyName)
            {
                case nameof(CurrencySettings.MainFiatCurrency):
                    MainFiatCurrency = FiatCurrency.GetFromCode(_currencySettings.MainFiatCurrency);
                    break;
                case nameof(DisplaySettings.ShowHiddenAccounts):
                    _ = FetchAccounts();
                    break;
            }
        });
    }

    private void OnTransactionListChangedReceive(object recipient, TransactionListChanged message)
    {
        _ = FetchAccounts();
    }

    private void FilterStateOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(CurrentMonthYearDisplay));
    }

    private void SecureModeStateOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        void ApplySecureMode()
        {
            OnPropertyChanged(nameof(DisplayWealthInSats));
            OnPropertyChanged(nameof(DisplayWealthInFiat));
            OnPropertyChanged(nameof(DisplayAllWealthInFiat));
            OnPropertyChanged(nameof(DisplayAssetsWealth));
            OnPropertyChanged(nameof(DisplayWealthInBtcRatio));

            // Update account display for secure mode
            foreach (var account in Accounts)
            {
                account.SecureModeEnabled = _secureModeState.IsEnabled;
            }

            // Update accounts and group headers in the flat list
            foreach (var item in AccountListItems)
            {
                if (item is AccountViewModel account)
                {
                    account.SecureModeEnabled = _secureModeState.IsEnabled;
                }
                else if (item is AccountGroupHeaderViewModel groupHeader)
                {
                    groupHeader.SecureModeEnabled = _secureModeState.IsEnabled;
                }
            }
        }

        if (Avalonia.Application.Current is null || Dispatcher.UIThread.CheckAccess())
            ApplySecureMode();
        else
            Dispatcher.UIThread.Post(ApplySecureMode);
    }

    public string DisplayWealthInSats => _secureModeState.IsEnabled ? "---" : CurrencyDisplay.FormatSatsAsBitcoin(_animatedWealthInSats);
    public string DisplayWealthInFiat => _secureModeState.IsEnabled ? "---" : CurrencyDisplay.FormatFiat(_animatedWealthInFiat, _currencySettings?.MainFiatCurrency ?? "USD");
    public string DisplayAllWealthInFiat => _secureModeState.IsEnabled ? "---" : CurrencyDisplay.FormatFiat(_animatedAllWealthInFiat, _currencySettings?.MainFiatCurrency ?? "USD");
    public string DisplayAssetsWealth => _secureModeState.IsEnabled ? "---" : CurrencyDisplay.FormatFiat(_animatedAssetsWealth, _currencySettings?.MainFiatCurrency ?? "USD");
    public string DisplayWealthInBtcRatio => _secureModeState.IsEnabled ? "---" : _animatedWealthInBtcRatio.ToString("F1", CultureInfo.InvariantCulture) + "%";

    private void AccountsTotalStateOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (_accountsTotalState is null) return;
            if (_currencySettings is null) return;

            // Keep string properties updated for compatibility
            AllWealthInSats = CurrencyDisplay.FormatSatsAsBitcoin(_accountsTotalState.CurrentWealth.AllWealthInSats);
            WealthInSats = CurrencyDisplay.FormatSatsAsBitcoin(_accountsTotalState.CurrentWealth.WealthInSats);
            WealthNotInSats = CurrencyDisplay.FormatSatsAsBitcoin(_accountsTotalState.CurrentWealth.AllWealthInSats -
                                                                 _accountsTotalState.CurrentWealth.WealthInSats);
            AllWealthInFiat = CurrencyDisplay.FormatFiat(_accountsTotalState.CurrentWealth.AllWealthInMainFiatCurrency,
                _currencySettings.MainFiatCurrency);
            WealthInFiat = CurrencyDisplay.FormatFiat(_accountsTotalState.CurrentWealth.WealthInMainFiatCurrency,
                _currencySettings.MainFiatCurrency);
            WealthInBtcRatio =
                _accountsTotalState.CurrentWealth.WealthInBtcRatio.ToString(CultureInfo.InvariantCulture) + "%";

            // Start animation to new target values
            // Note: DisplayAllWealthInFiat now shows NetWorth (accounts + assets)
            StartWealthAnimation(
                _accountsTotalState.CurrentWealth.WealthInSats,
                _accountsTotalState.CurrentWealth.WealthInMainFiatCurrency,
                _accountsTotalState.CurrentWealth.NetWorthInMainFiatCurrency,
                _accountsTotalState.CurrentWealth.WealthInBtcRatio,
                _accountsTotalState.CurrentWealth.AssetsWealthInMainFiatCurrency);

            IsRatesLive = _ratesState.IsUpToDate;
        });
    }

    private void StartWealthAnimation(long targetSats, decimal targetFiat, decimal targetAllFiat, decimal targetRatio, decimal targetAssets)
    {
        // Store current animated values as start values
        _startWealthInSats = _animatedWealthInSats;
        _startWealthInFiat = _animatedWealthInFiat;
        _startAllWealthInFiat = _animatedAllWealthInFiat;
        _startWealthInBtcRatio = _animatedWealthInBtcRatio;
        _startAssetsWealth = _animatedAssetsWealth;

        // Set target values
        _targetWealthInSats = targetSats;
        _targetWealthInFiat = targetFiat;
        _targetAllWealthInFiat = targetAllFiat;
        _targetWealthInBtcRatio = targetRatio;
        _targetAssetsWealth = targetAssets;

        // If all values are the same, no need to animate
        if (_startWealthInSats == _targetWealthInSats &&
            _startWealthInFiat == _targetWealthInFiat &&
            _startAllWealthInFiat == _targetAllWealthInFiat &&
            _startWealthInBtcRatio == _targetWealthInBtcRatio &&
            _startAssetsWealth == _targetAssetsWealth)
        {
            return;
        }

        // Skip animation if values are very close — just snap to target to reduce UI churn
        const long satsEpsilon = 100; // 100 sats
        const decimal fiatEpsilon = 0.01m; // 1 cent
        if (Math.Abs(_startWealthInSats - _targetWealthInSats) <= satsEpsilon &&
            Math.Abs(_startWealthInFiat - _targetWealthInFiat) <= fiatEpsilon &&
            Math.Abs(_startAllWealthInFiat - _targetAllWealthInFiat) <= fiatEpsilon &&
            Math.Abs(_startWealthInBtcRatio - _targetWealthInBtcRatio) <= 0.01m &&
            Math.Abs(_startAssetsWealth - _targetAssetsWealth) <= fiatEpsilon)
        {
            _animatedWealthInSats = _targetWealthInSats;
            _animatedWealthInFiat = _targetWealthInFiat;
            _animatedAllWealthInFiat = _targetAllWealthInFiat;
            _animatedWealthInBtcRatio = _targetWealthInBtcRatio;
            _animatedAssetsWealth = _targetAssetsWealth;

            Dispatcher.UIThread.Post(() =>
            {
                OnPropertyChanged(nameof(DisplayWealthInSats));
                OnPropertyChanged(nameof(DisplayWealthInFiat));
                OnPropertyChanged(nameof(DisplayAllWealthInFiat));
                OnPropertyChanged(nameof(DisplayAssetsWealth));
                OnPropertyChanged(nameof(DisplayWealthInBtcRatio));
            });
            return;
        }

        // Stop any existing animation
        _wealthAnimationTimer?.Dispose();

        _wealthAnimationStartTime = DateTime.UtcNow;
        _wealthAnimationTimer = new Timer(OnWealthAnimationTick, null, 0, WealthAnimationIntervalMs);
    }

    private void OnWealthAnimationTick(object? state)
    {
        var elapsed = (DateTime.UtcNow - _wealthAnimationStartTime).TotalMilliseconds;
        var progress = Math.Min(elapsed / WealthAnimationDurationMs, 1.0);

        // Cubic ease-out: 1 - (1 - t)^3
        var easedProgress = 1 - Math.Pow(1 - progress, 3);

        // Interpolate all values
        var currentSats = _startWealthInSats + (long)(easedProgress * (_targetWealthInSats - _startWealthInSats));
        var currentFiat = _startWealthInFiat + (decimal)easedProgress * (_targetWealthInFiat - _startWealthInFiat);
        var currentAllFiat = _startAllWealthInFiat + (decimal)easedProgress * (_targetAllWealthInFiat - _startAllWealthInFiat);
        var currentRatio = _startWealthInBtcRatio + (decimal)easedProgress * (_targetWealthInBtcRatio - _startWealthInBtcRatio);
        var currentAssets = _startAssetsWealth + (decimal)easedProgress * (_targetAssetsWealth - _startAssetsWealth);

        Dispatcher.UIThread.Post(() =>
        {
            _animatedWealthInSats = currentSats;
            _animatedWealthInFiat = currentFiat;
            _animatedAllWealthInFiat = currentAllFiat;
            _animatedWealthInBtcRatio = currentRatio;
            _animatedAssetsWealth = currentAssets;

            OnPropertyChanged(nameof(DisplayWealthInSats));
            OnPropertyChanged(nameof(DisplayWealthInFiat));
            OnPropertyChanged(nameof(DisplayAllWealthInFiat));
            OnPropertyChanged(nameof(DisplayAssetsWealth));
            OnPropertyChanged(nameof(DisplayWealthInBtcRatio));
        });

        if (progress >= 1.0)
        {
            _wealthAnimationTimer?.Dispose();
            _wealthAnimationTimer = null;
        }
    }

    private async Task InitializeAsync()
    {
        SubContent = _transactionListViewModel;

        if (_accountDisplayOrderManager is null) return;

        await _accountDisplayOrderManager.NormalizeDisplayOrdersAsync(null);

        Dispatcher.UIThread.Post(() =>
        {
            _ = FetchAccounts();
            _transactionListViewModel.FetchTransactionsCommand.Execute(null);

            SelectedAccount = Accounts.FirstOrDefault();
        });
    }

    private (decimal? total, string? currency, bool isBtc) CalculateGroupTotal(List<AccountViewModel> groupAccounts, string groupTotalCurrencyStr)
    {
        var totalCurrency = AccountGroupTotalCurrency.FromStorageString(groupTotalCurrencyStr);

        // Validate currency is available; fallback to default if not
        var availableCurrencies = _configurationManager?.GetAvailableFiatCurrencies();
        totalCurrency = totalCurrency.FallbackToDefaultIfUnavailable(availableCurrencies);

        string targetCurrency;
        bool isBtcTotal;

        switch (totalCurrency.Type)
        {
            case AccountGroupTotalCurrency.TotalCurrencyType.DefaultFiat:
                targetCurrency = _currencySettings?.MainFiatCurrency ?? FiatCurrency.Usd.Code;
                isBtcTotal = false;
                break;
            case AccountGroupTotalCurrency.TotalCurrencyType.Bitcoin:
                targetCurrency = "SATS";
                isBtcTotal = true;
                break;
            case AccountGroupTotalCurrency.TotalCurrencyType.SpecificFiat:
                targetCurrency = totalCurrency.CurrencyCode!;
                isBtcTotal = false;
                break;
            default:
                targetCurrency = _currencySettings?.MainFiatCurrency ?? FiatCurrency.Usd.Code;
                isBtcTotal = false;
                break;
        }

        var bitcoinPrice = _ratesState.BitcoinPrice;
        var fiatRates = _ratesState.FiatRates;

        if (bitcoinPrice is null || fiatRates is null)
            return (null, targetCurrency, isBtcTotal);

        decimal total = 0;

        foreach (var account in groupAccounts)
        {
            if (account.IsBtcAccount)
            {
                if (account.SatsTotal.HasValue)
                {
                    total += _currencyConversionService.Convert(
                        account.SatsTotal.Value,
                        "SATS",
                        targetCurrency,
                        bitcoinPrice,
                        fiatRates);
                }
            }
            else
            {
                if (account.FiatTotal.HasValue && account.Currency is not null)
                {
                    total += _currencyConversionService.Convert(
                        account.FiatTotal.Value,
                        account.Currency,
                        targetCurrency,
                        bitcoinPrice,
                        fiatRates);
                }
            }
        }

        return (total, targetCurrency, isBtcTotal);
    }

    private async Task FetchAccounts()
    {
        if (_displaySettings is null) return;

        var currentSelectedAccountId = SelectedAccount?.Id;

        var accounts = await _queryDispatcher.DispatchAsync(new GetAccountSummariesQuery(_displaySettings.ShowHiddenAccounts));
        var groups = await _queryDispatcher.DispatchAsync(new GetAccountGroupsQuery());

        WeakReferenceMessenger.Default.Send(accounts);

        // Build all accounts list (for compatibility with existing code)
        Accounts.Clear();
        Accounts.AddRange(accounts.Items.Select(x => new AccountViewModel(x) { SecureModeEnabled = _secureModeState.IsEnabled }));

        // Build flat list with group headers interspersed
        AccountListItems.Clear();
        var listItems = new List<IAccountListItem>();

        // First, add grouped accounts with their headers
        foreach (var group in groups.OrderBy(g => g.DisplayOrder))
        {
            var groupAccounts = accounts.Items
                .Where(a => a.GroupId == group.Id)
                .Select(x => new AccountViewModel(x) { SecureModeEnabled = _secureModeState.IsEnabled })
                .ToList();

            // Only add group header if it has accounts
            if (groupAccounts.Count > 0)
            {
                var (groupTotal, targetCurrency, isBtc) = CalculateGroupTotal(groupAccounts, group.TotalCurrency);
                var header = new AccountGroupHeaderViewModel(group.Id, group.Name, groupTotal, targetCurrency, isBtc, _secureModeState.IsEnabled);
                listItems.Add(header);
                listItems.AddRange(groupAccounts);
            }
        }

        // Then add ungrouped accounts
        var ungrouped = accounts.Items
            .Where(a => a.GroupId is null)
            .Select(x => new AccountViewModel(x) { SecureModeEnabled = _secureModeState.IsEnabled });

        listItems.AddRange(ungrouped);
        AccountListItems.AddRange(listItems);

        // Populate available groups for the "Move to Group" context menu
        AvailableGroups.Clear();
        AvailableGroups.AddRange(groups.OrderBy(g => g.Name).Select(g => new AccountGroupMenuItem(g.Id, g.Name)));

        if (currentSelectedAccountId is not null)
            SelectedAccount = AccountListItems
                .OfType<AccountViewModel>()
                .SingleOrDefault(x => x.Id == currentSelectedAccountId);
    }

    #region Account operations

    [RelayCommand]
    private async Task AddAccount()
    {
        var ownerWindow = GetUserControlOwnerWindow!();

        var window =
            (ManageAccountView)await _modalFactory!.CreateAsync(ApplicationModalNames.ManageAccount, ownerWindow)!;

        var result = await window.ShowDialogSafeAsync<ManageAccountViewModel.Response?>(ownerWindow!);

        if (result is null)
            return;

        await _accountDisplayOrderManager!.NormalizeDisplayOrdersAsync(null);
        await FetchAccounts();
    }

    [RelayCommand]
    private async Task AddAccountGroup()
    {
        var ownerWindow = GetUserControlOwnerWindow!();

        var window =
            (ManageAccountGroupView)await _modalFactory!.CreateAsync(ApplicationModalNames.ManageAccountGroup, ownerWindow)!;

        var result = await window.ShowDialogSafeAsync<ManageAccountGroupViewModel.Response?>(ownerWindow!);

        if (result is null)
            return;

        await FetchAccounts();
    }

    [RelayCommand]
    private async Task EditAccountGroup(AccountGroupHeaderViewModel group)
    {
        var ownerWindow = GetUserControlOwnerWindow!();

        var window =
            (ManageAccountGroupView)await _modalFactory!.CreateAsync(ApplicationModalNames.ManageAccountGroup, ownerWindow, group.Id)!;

        var result = await window.ShowDialogSafeAsync<ManageAccountGroupViewModel.Response?>(ownerWindow!);

        if (result is null)
            return;

        await FetchAccounts();
    }

    [RelayCommand]
    private async Task DeleteAccountGroup(AccountGroupHeaderViewModel group)
    {
        var ownerWindow = GetUserControlOwnerWindow!();

        var confirmed = await MessageBoxHelper.ShowQuestionAsync(
            language.Transactions_DeleteGroup,
            language.Transactions_DeleteGroupConfirmation,
            ownerWindow!);

        if (!confirmed)
            return;

        var result = await _commandDispatcher.DispatchAsync(new DeleteAccountGroupCommand { GroupId = group.Id });

        if (result.IsFailure)
        {
            await MessageBoxHelper.ShowErrorAsync(language.Error, result.Error!.Message, ownerWindow!);
            return;
        }

        await FetchAccounts();
    }

    [RelayCommand]
    private async Task MoveUpAccountGroup(AccountGroupHeaderViewModel group)
    {
        await MoveAccountGroup(group.Id, moveUp: true);
    }

    [RelayCommand]
    private async Task MoveDownAccountGroup(AccountGroupHeaderViewModel group)
    {
        await MoveAccountGroup(group.Id, moveUp: false);
    }

    private async Task MoveAccountGroup(string groupId, bool moveUp)
    {
        // Get all groups ordered by display order
        var allGroups = (await _queryDispatcher.DispatchAsync(new GetAccountGroupsQuery()))
            .OrderBy(g => g.DisplayOrder).ToList();
        var currentIndex = allGroups.FindIndex(g => g.Id == groupId);

        if (currentIndex < 0) return;

        // Check if move is valid
        if (moveUp && currentIndex == 0) return;
        if (!moveUp && currentIndex == allGroups.Count - 1) return;

        // Calculate target index
        var targetIndex = moveUp ? currentIndex - 1 : currentIndex + 1;

        // Use the MoveAccountGroup command with the target position
        var result = await _commandDispatcher.DispatchAsync(new MoveAccountGroupCommand
        {
            GroupId = groupId,
            NewDisplayOrder = targetIndex
        });

        if (result.IsFailure)
        {
            await MessageBoxHelper.ShowErrorAsync(language.Error, result.Error!.Message, GetUserControlOwnerWindow()!);
            return;
        }

        await FetchAccounts();
    }

    [RelayCommand]
    private async Task EditAccount(AccountViewModel selectedAccount)
    {
        var ownerWindow = GetUserControlOwnerWindow!();

        var window = (ManageAccountView)await _modalFactory!.CreateAsync(ApplicationModalNames.ManageAccount,
            ownerWindow, selectedAccount.Id)!;

        var result = await window.ShowDialogSafeAsync<ManageAccountViewModel.Response?>(ownerWindow!);

        if (result is null)
            return;

        await _accountDisplayOrderManager!.NormalizeDisplayOrdersAsync(null);
        await FetchAccounts();
    }

    [RelayCommand]
    private async Task HideAccount(AccountViewModel selectedAccount)
    {
        var result = await _commandDispatcher.DispatchAsync(new ChangeAccountVisibilityCommand
        {
            AccountId = selectedAccount.Id,
            Visible = false
        });

        if (result.IsFailure)
        {
            await MessageBoxHelper.ShowErrorAsync(language.Error, result.Error!.Message, GetUserControlOwnerWindow()!);
            return;
        }

        await _accountDisplayOrderManager!.NormalizeDisplayOrdersAsync(null);
        await FetchAccounts();
    }

    [RelayCommand]
    private async Task ShowAccount(AccountViewModel selectedAccount)
    {
        var result = await _commandDispatcher.DispatchAsync(new ChangeAccountVisibilityCommand
        {
            AccountId = selectedAccount.Id,
            Visible = true
        });

        if (result.IsFailure)
        {
            await MessageBoxHelper.ShowErrorAsync(language.Error, result.Error!.Message, GetUserControlOwnerWindow()!);
            return;
        }

        await _accountDisplayOrderManager!.NormalizeDisplayOrdersAsync(null);
        await FetchAccounts();
    }

    [RelayCommand]
    private async Task DeleteAccount(AccountViewModel selectedAccount)
    {
        var result = await _commandDispatcher.DispatchAsync(new DeleteAccountCommand
        {
            AccountId = selectedAccount.Id
        });

        if (result.IsFailure)
        {
            await MessageBoxHelper.ShowErrorAsync(language.Error, result.Error!.Message, GetUserControlOwnerWindow()!);
            return;
        }

        await _accountDisplayOrderManager!.NormalizeDisplayOrdersAsync(null);
        await FetchAccounts();
        _transactionListViewModel.FetchTransactionsCommand.Execute(null);
    }

    [RelayCommand]
    private async Task MoveUpAccount(AccountViewModel selectedAccount)
    {
        await _accountDisplayOrderManager!.NormalizeDisplayOrdersAsync(
            new AccountOrderAction(new AccountId(selectedAccount.Id), true));

        await FetchAccounts();
    }

    [RelayCommand]
    private async Task MoveDownAccount(AccountViewModel selectedAccount)
    {
        await _accountDisplayOrderManager!.NormalizeDisplayOrdersAsync(
            new AccountOrderAction(new AccountId(selectedAccount.Id), false));

        await FetchAccounts();
    }

    [RelayCommand]
    private Task SelectAllAccounts()
    {
        SelectedAccount = null;
        return Task.CompletedTask;
    }

    /// <summary>
    /// Stores the account for which the context menu was opened.
    /// Set by SetContextMenuAccount command when "Move to Group" submenu is opened.
    /// </summary>
    private AccountViewModel? _contextMenuAccount;

    [RelayCommand]
    private void SetContextMenuAccount(AccountViewModel? account)
    {
        _contextMenuAccount = account;
    }

    [RelayCommand]
    private async Task MoveAccountToGroup(AccountGroupMenuItem? group)
    {
        if (group is null || _contextMenuAccount is null) return;

        var result = await _commandDispatcher.DispatchAsync(
            new MoveAccountToGroupCommand
            {
                AccountId = _contextMenuAccount.Id,
                TargetGroupId = group.Id
            });

        if (result.IsFailure)
        {
            await MessageBoxHelper.ShowErrorAsync(language.Error, result.Error!.Message, GetUserControlOwnerWindow()!);
            return;
        }

        await FetchAccounts();
    }

    [RelayCommand]
    private async Task RemoveAccountFromGroup(AccountViewModel? selectedAccount)
    {
        if (selectedAccount is null) return;

        var result = await _commandDispatcher.DispatchAsync(
            new MoveAccountToGroupCommand
            {
                AccountId = selectedAccount.Id,
                TargetGroupId = null
            });

        if (result.IsFailure)
        {
            await MessageBoxHelper.ShowErrorAsync(language.Error, result.Error!.Message, GetUserControlOwnerWindow()!);
            return;
        }

        await FetchAccounts();
    }

    #endregion

    /// <summary>
    /// Returns the current month and year formatted for display (e.g., "January 2026")
    /// </summary>
    public string CurrentMonthYearDisplay =>
        DateOnly.FromDateTime(_filterState!.MainDate).ToString("MMMM yyyy", CultureInfo.CurrentCulture);

    partial void OnSelectedAccountChanged(AccountViewModel? value)
    {
        WeakReferenceMessenger.Default.Send(new AccountSelectedChanged(value));
    }

    public void Dispose()
    {
        _wealthAnimationTimer?.Dispose();
        _wealthAnimationTimer = null;

        _transactionListViewModel?.Dispose();

        if (_accountsTotalState is not null)
            _accountsTotalState.PropertyChanged -= AccountsTotalStateOnPropertyChanged;

        if (_filterState is not null)
            _filterState.PropertyChanged -= FilterStateOnPropertyChanged;

        _secureModeState.PropertyChanged -= SecureModeStateOnPropertyChanged;

        WeakReferenceMessenger.Default.Unregister<TransactionListChanged>(this);
        WeakReferenceMessenger.Default.Unregister<SettingsChangedMessage>(this);
    }

    public override async Task RefreshAsync()
    {
        await FetchAccounts();
        _transactionListViewModel.FetchTransactionsCommand.Execute(null);
    }

    public override MainViewTabNames TabName => MainViewTabNames.TransactionsPageContent;
}

/// <summary>
/// Represents a group option in the "Move to Group" context menu.
/// </summary>
public record AccountGroupMenuItem(string Id, string Name)
{
    public override string ToString() => Name;
}
