using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Collections;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Queries;
using Valt.App.Modules.Alerts.DTOs;
using Valt.App.Modules.Budget.FixedExpenses.Commands.IgnoreFixedExpense;
using Valt.App.Modules.Budget.FixedExpenses.Commands.MarkFixedExpenseAsPaid;
using Valt.App.Modules.Budget.FixedExpenses.Commands.UndoIgnoreFixedExpense;
using Valt.App.Modules.Budget.FixedExpenses.Commands.UnmarkFixedExpenseAsPaid;
using Valt.App.Modules.Budget.FixedExpenses.Queries.GetFixedExpensesOfMonth;
using Valt.Core.Common;
using Valt.Core.Kernel.Abstractions.Time;
using Valt.Core.Kernel.Factories;
using Valt.Core.Modules.Budget.Accounts;
using Valt.Core.Modules.Budget.Categories;
using Valt.Core.Modules.Budget.FixedExpenses;
using Valt.Core.Modules.Budget.Transactions;
using Valt.Infra.Kernel;
using Valt.Infra.Settings;
using Valt.UI.Base;
using Valt.UI.Helpers;
using Valt.UI.Services;
using Valt.UI.State;
using Valt.UI.UserControls;
using Valt.UI.Views.Main.Modals.FixedExpenseEditor;
using Valt.UI.Views.Main.Modals.FixedExpenseHistory;
using Valt.UI.Views.Main.Modals.FixedExpenseOverview;
using Valt.UI.Views.Main.Modals.ManageFixedExpenses;
using Valt.UI.Views.Main.Modals.TransactionEditor;
using Valt.UI.Views.Main.Tabs.Transactions.Models;

namespace Valt.UI.Views.Main.Tabs.Transactions;

public partial class FixedExpensesPanelViewModel : ValtViewModel, IDisposable
{
    private readonly IModalFactory _modalFactory = null!;
    private readonly IQueryDispatcher _queryDispatcher = null!;
    private readonly ICommandDispatcher _commandDispatcher = null!;
    private readonly RatesState _ratesState = null!;
    private readonly CurrencySettings _currencySettings = null!;
    private readonly FilterState _filterState = null!;
    private readonly IClock _clock = null!;
    private readonly ILogger<FixedExpensesPanelViewModel> _logger = null!;
    private readonly SecureModeState _secureModeState = null!;
    private string? _pendingTargetFixedExpenseId;

    [ObservableProperty] private AvaloniaList<FixedExpensesEntryViewModel> _fixedExpenseEntries = new();

    [ObservableProperty] private FixedExpensesEntryViewModel? _selectedFixedExpense;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayRemainingFixedExpensesAmount))]
    private string _remainingFixedExpensesAmount = string.Empty;

    [ObservableProperty] private string? _remainingFixedExpensesTooltip;

    public FixedExpensesPanelViewModel(
        IModalFactory modalFactory,
        IQueryDispatcher queryDispatcher,
        ICommandDispatcher commandDispatcher,
        RatesState ratesState,
        CurrencySettings currencySettings,
        FilterState filterState,
        IClock clock,
        ILogger<FixedExpensesPanelViewModel> logger,
        SecureModeState secureModeState)
    {
        _modalFactory = modalFactory;
        _queryDispatcher = queryDispatcher;
        _commandDispatcher = commandDispatcher;
        _ratesState = ratesState;
        _currencySettings = currencySettings;
        _filterState = filterState;
        _clock = clock;
        _logger = logger;
        _secureModeState = secureModeState;

        _filterState.PropertyChanged += FilterStateOnPropertyChanged;
        _secureModeState.PropertyChanged += SecureModeStateOnPropertyChanged;

        WeakReferenceMessenger.Default.Register<TransactionListChanged>(this, OnTransactionListChangedReceive);
        WeakReferenceMessenger.Default.Register<FilterDateRangeChanged>(this, OnFilterDateRangeChangedReceive);
        WeakReferenceMessenger.Default.Register<NavigateToAlertTargetMessage>(this, OnNavigateToAlertTarget);

        _ = FetchFixedExpenses();
    }

    private void OnNavigateToAlertTarget(object recipient, NavigateToAlertTargetMessage message)
    {
        if (message.Category != AlertCategory.FixedExpense)
            return;

        var target = FixedExpenseEntries.FirstOrDefault(e => e.Id == message.TargetEntityId);
        if (target is not null)
        {
            SelectedFixedExpense = target;
            return;
        }

        _pendingTargetFixedExpenseId = message.TargetEntityId;
        var today = _clock.GetCurrentLocalDate();
        if (_filterState.MainDate.Year != today.Year || _filterState.MainDate.Month != today.Month)
        {
            var targetMonth = new DateTime(today.Year, today.Month, 1);
            _filterState.MainDate = targetMonth;
            _filterState.Range = new DateRange(targetMonth, targetMonth.AddMonths(1).AddDays(-1));
        }
    }

    private void FilterStateOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(FixedExpenseCurrentMonthDescription));
    }

    private void SecureModeStateOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            OnPropertyChanged(nameof(DisplayRemainingFixedExpensesAmount));
            OnPropertyChanged(nameof(IsSecureModeEnabled));
        });
    }

    private void OnTransactionListChangedReceive(object recipient, TransactionListChanged message)
    {
        _ = FetchFixedExpenses();
    }

    private void OnFilterDateRangeChangedReceive(object recipient, FilterDateRangeChanged message)
    {
        _ = FetchFixedExpenses();
    }

    public string DisplayRemainingFixedExpensesAmount => _secureModeState.IsEnabled ? "---" : RemainingFixedExpensesAmount;

    public bool IsSecureModeEnabled => _secureModeState.IsEnabled;

    public string FixedExpenseCurrentMonthDescription =>
        $"({DateOnly.FromDateTime(_filterState.MainDate).ToString("MM/yy")})";

    private async Task FetchFixedExpenses()
    {
        try
        {
            var value = DateOnly.FromDateTime(_filterState.MainDate);
            var fixedExpenses = (await _queryDispatcher.DispatchAsync(new GetFixedExpensesOfMonthQuery(value)))
                .OrderBy(x => x.State)
                .ThenBy(x => x.ReferenceDate)
                .ToList();

            var minTotal = 0m;
            var maxTotal = 0m;

            var fixedExpenseHelper = new FixedExpenseHelper(_ratesState, _currencySettings);

            var currentLocalDate = _clock.GetCurrentLocalDate();
            var entries = new List<FixedExpensesEntryViewModel>();

            foreach (var fixedExpense in fixedExpenses)
            {
                entries.Add(new FixedExpensesEntryViewModel(fixedExpense, currentLocalDate));

                if (fixedExpense.State != FixedExpenseRecordState.Empty)
                    continue;

                var (fixedAmountMin, fixedAmountMax) = fixedExpenseHelper.CalculateFixedExpenseRange(
                    fixedExpense.FixedAmount,
                    fixedExpense.RangedAmountMin, fixedExpense.RangedAmountMax,
                    fixedExpense.Currency);

                minTotal += fixedAmountMin;
                maxTotal += fixedAmountMax;
            }

            FixedExpenseEntries.Clear();
            FixedExpenseEntries.AddRange(entries);

            if (!string.IsNullOrEmpty(_pendingTargetFixedExpenseId))
            {
                var pendingTarget = FixedExpenseEntries.FirstOrDefault(e => e.Id == _pendingTargetFixedExpenseId);
                _pendingTargetFixedExpenseId = null;
                if (pendingTarget is not null)
                {
                    SelectedFixedExpense = pendingTarget;
                }
            }

            if (minTotal == maxTotal)
            {
                RemainingFixedExpensesAmount =
                    $"{CurrencyDisplay.FormatFiat(minTotal, _currencySettings.MainFiatCurrency)}";
                RemainingFixedExpensesTooltip = null;
            }
            else
            {
                var middle = (maxTotal + minTotal) / 2;

                RemainingFixedExpensesAmount =
                    $"~ {CurrencyDisplay.FormatFiat(middle, _currencySettings.MainFiatCurrency)}";
                RemainingFixedExpensesTooltip =
                    $"{CurrencyDisplay.FormatFiat(minTotal, _currencySettings.MainFiatCurrency)} - {CurrencyDisplay.FormatFiat(maxTotal, _currencySettings.MainFiatCurrency)}";
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching fixed expenses");
        }
    }

    partial void OnSelectedFixedExpenseChanged(FixedExpensesEntryViewModel? value)
    {
        WeakReferenceMessenger.Default.Send(new FixedExpenseChanged(value));
    }

    #region Commands

    [RelayCommand]
    private async Task OpenFixedExpenseOverview()
    {
        var ownerWindow = GetUserControlOwnerWindow();

        var window = (FixedExpenseOverviewView)await _modalFactory.CreateAsync(
            ApplicationModalNames.FixedExpenseOverview,
            ownerWindow, null)!;

        _ = await window.ShowDialogSafeAsync<FixedExpenseOverviewViewModel.Response?>(ownerWindow!);

        await FetchFixedExpenses();
    }

    [RelayCommand]
    private async Task ManageFixedExpenses()
    {
        var ownerWindow = GetUserControlOwnerWindow();

        var window = (ManageFixedExpensesView)await _modalFactory.CreateAsync(
            ApplicationModalNames.ManageFixedExpenses,
            ownerWindow, null)!;

        _ = await window.ShowDialogSafeAsync<ManageFixedExpensesViewModel.Response?>(ownerWindow!);

        await FetchFixedExpenses();
    }

    [RelayCommand]
    private async Task EditFixedExpense(FixedExpensesEntryViewModel? entry)
    {
        if (entry is null)
            return;

        var ownerWindow = GetUserControlOwnerWindow();

        var window = (FixedExpenseEditorView)await _modalFactory.CreateAsync(
            ApplicationModalNames.FixedExpenseEditor,
            ownerWindow, new FixedExpenseEditorViewModel.Request()
            {
                FixedExpenseId = entry.Id
            })!;

        _ = await window.ShowDialogSafeAsync<FixedExpenseEditorViewModel.Response?>(ownerWindow!);

        await FetchFixedExpenses();
    }

    [RelayCommand]
    private async Task ViewHistory(FixedExpensesEntryViewModel? entry)
    {
        if (entry is null)
            return;

        var ownerWindow = GetUserControlOwnerWindow();
        var window = (FixedExpenseHistoryView)await _modalFactory.CreateAsync(
            ApplicationModalNames.FixedExpenseHistory,
            ownerWindow, new FixedExpenseHistoryViewModel.Request
            {
                FixedExpenseId = entry.Id
            })!;

        _ = await window.ShowDialogSafeAsync<object?>(ownerWindow!);
    }

    [RelayCommand]
    private async Task OpenFixedExpense()
    {
        if (SelectedFixedExpense is null)
            return;

        TransactionEditorViewModel.Request request;
        if (SelectedFixedExpense.Paid)
        {
            request = new TransactionEditorViewModel.Request()
            {
                TransactionId = new TransactionId(SelectedFixedExpense.TransactionId!)
            };
        }
        else
        {
            request = new TransactionEditorViewModel.Request()
            {
                Date = DateTime.Now,
                AccountId = SelectedFixedExpense.DefaultAccountId is not null
                    ? new AccountId(SelectedFixedExpense.DefaultAccountId)
                    : null,
                CopyTransaction = false,
                DefaultFromFiatValue = SelectedFixedExpense.FixedAmount is not null
                    ? FiatValue.New(SelectedFixedExpense.FixedAmount)
                    : null,
                FixedExpenseReference =
                    new TransactionFixedExpenseReference(SelectedFixedExpense.Id, SelectedFixedExpense.ReferenceDate),
                Name = SelectedFixedExpense.Name,
                CategoryId = new CategoryId(SelectedFixedExpense!.CategoryId!)
            };
        }

        var ownerWindow = GetUserControlOwnerWindow()!;

        var modal =
            (TransactionEditorView)await _modalFactory.CreateAsync(ApplicationModalNames.TransactionEditor,
                ownerWindow,
                request)!;

        var result = await modal.ShowDialogSafeAsync<TransactionEditorViewModel.Response?>(ownerWindow);

        if (result is null)
            return;

        WeakReferenceMessenger.Default.Send(new TransactionListChanged());
        await FetchFixedExpenses();
    }

    [RelayCommand(CanExecute = nameof(CanIgnoreFixedExpense))]
    public async Task IgnoreFixedExpense(FixedExpensesEntryViewModel? entry)
    {
        if (entry is null)
            return;

        await _commandDispatcher.DispatchAsync(new IgnoreFixedExpenseCommand(entry.Id, entry.ReferenceDate));
        await FetchFixedExpenses();
    }

    public bool CanIgnoreFixedExpense(FixedExpensesEntryViewModel? entry) =>
        entry?.State == FixedExpenseRecordState.Empty;

    [RelayCommand(CanExecute = nameof(CanMarkFixedExpenseAsPaid))]
    public async Task MarkFixedExpenseAsPaid(FixedExpensesEntryViewModel? entry)
    {
        if (entry is null)
            return;

        await _commandDispatcher.DispatchAsync(new MarkFixedExpenseAsPaidCommand(entry.Id, entry.ReferenceDate));
        await FetchFixedExpenses();
    }

    public bool CanMarkFixedExpenseAsPaid(FixedExpensesEntryViewModel? entry) =>
        entry?.State is FixedExpenseRecordState.Empty or FixedExpenseRecordState.Ignored;

    [RelayCommand(CanExecute = nameof(CanUndoIgnoreFixedExpense))]
    public async Task UndoIgnoreFixedExpense(FixedExpensesEntryViewModel? entry)
    {
        if (entry is null)
            return;

        await _commandDispatcher.DispatchAsync(new UndoIgnoreFixedExpenseCommand(entry.Id, entry.ReferenceDate));
        await FetchFixedExpenses();
    }

    public bool CanUndoIgnoreFixedExpense(FixedExpensesEntryViewModel? entry) =>
        entry?.State is FixedExpenseRecordState.Ignored;

    [RelayCommand(CanExecute = nameof(CanUnmarkFixedExpenseAsPaid))]
    public async Task UnmarkFixedExpenseAsPaid(FixedExpensesEntryViewModel? entry)
    {
        if (entry is null)
            return;

        await _commandDispatcher.DispatchAsync(new UnmarkFixedExpenseAsPaidCommand(entry.Id, entry.ReferenceDate));
        await FetchFixedExpenses();
    }

    public bool CanUnmarkFixedExpenseAsPaid(FixedExpensesEntryViewModel? entry) =>
        entry?.State is FixedExpenseRecordState.ManuallyPaid;

    #endregion

    public void Dispose()
    {
        _filterState.PropertyChanged -= FilterStateOnPropertyChanged;
        _secureModeState.PropertyChanged -= SecureModeStateOnPropertyChanged;

        WeakReferenceMessenger.Default.Unregister<TransactionListChanged>(this);
        WeakReferenceMessenger.Default.Unregister<FilterDateRangeChanged>(this);
        WeakReferenceMessenger.Default.Unregister<NavigateToAlertTargetMessage>(this);
    }
}
