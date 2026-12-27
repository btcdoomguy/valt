using System;
using System.ComponentModel;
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
using Valt.App.Modules.Goals.Commands.CopyGoalsFromLastMonth;
using Valt.App.Modules.Goals.Commands.DeleteGoal;
using Valt.App.Modules.Goals.Commands.RecalculateGoal;
using Valt.App.Modules.Goals.Commands.SetGoalRecurrence;
using Valt.App.Modules.Goals.Contracts;
using Valt.App.Modules.Goals.DTOs;
using Valt.App.Modules.Goals.Queries.GetGoals;
using Valt.App.Modules.Goals.Queries.GetGoalContributingTransactions;
using Valt.Core.Modules.Goals;
using Valt.Infra.Modules.Goals.Services;
using Valt.Infra.Settings;
using Valt.UI.Base;
using Valt.UI.Lang;
using Valt.UI.Services;
using Valt.UI.Services.MessageBoxes;
using Valt.UI.State;
using Valt.UI.UserControls;
using Valt.UI.Views.Main.Modals.GoalSummary;
using Valt.UI.Views.Main.Modals.ManageGoal;
using Valt.UI.Views.Main.Tabs.Transactions.Models;

namespace Valt.UI.Views.Main.Tabs.Transactions;

public partial class GoalsPanelViewModel : ValtViewModel, IDisposable
{
    private readonly ICommandDispatcher _commandDispatcher = null!;
    private readonly IQueryDispatcher _queryDispatcher = null!;
    private readonly IModalFactory _modalFactory = null!;
    private readonly IGoalProgressState _goalProgressState = null!;
    private readonly CurrencySettings _currencySettings = null!;
    private readonly FilterState _filterState = null!;
    private readonly ILogger<GoalsPanelViewModel> _logger = null!;
    private readonly SecureModeState _secureModeState = null!;
    private string? _pendingTargetGoalId;

    [ObservableProperty] private AvaloniaList<GoalEntryViewModel> _goalEntries = new();

    [ObservableProperty] private GoalEntryViewModel? _selectedGoal;

    public GoalsPanelViewModel(
        ICommandDispatcher commandDispatcher,
        IQueryDispatcher queryDispatcher,
        IModalFactory modalFactory,
        IGoalProgressState goalProgressState,
        CurrencySettings currencySettings,
        FilterState filterState,
        ILogger<GoalsPanelViewModel> logger,
        SecureModeState secureModeState)
    {
        _commandDispatcher = commandDispatcher;
        _queryDispatcher = queryDispatcher;
        _modalFactory = modalFactory;
        _goalProgressState = goalProgressState;
        _currencySettings = currencySettings;
        _filterState = filterState;
        _logger = logger;
        _secureModeState = secureModeState;

        _filterState.PropertyChanged += FilterStateOnPropertyChanged;
        _secureModeState.PropertyChanged += SecureModeStateOnPropertyChanged;

        WeakReferenceMessenger.Default.Register<FilterDateRangeChanged>(this, OnFilterDateRangeChangedReceive);
        WeakReferenceMessenger.Default.Register<GoalListChanged>(this, OnGoalListChangedReceive);
        WeakReferenceMessenger.Default.Register<GoalProgressUpdated>(this, OnGoalProgressUpdatedReceive);
        WeakReferenceMessenger.Default.Register<NavigateToAlertTargetMessage>(this, OnNavigateToAlertTarget);

        _ = FetchGoals();
    }

    private void OnNavigateToAlertTarget(object recipient, NavigateToAlertTargetMessage message)
    {
        if (message.Category != AlertCategory.DecreasingGoal)
            return;

        var target = GoalEntries.FirstOrDefault(g => g.Id == message.TargetEntityId);
        if (target is not null)
        {
            SelectedGoal = target;
            return;
        }

        _pendingTargetGoalId = message.TargetEntityId;
        var today = DateTime.Today;
        if (_filterState.MainDate.Year != today.Year || _filterState.MainDate.Month != today.Month)
        {
            var targetMonth = new DateTime(today.Year, today.Month, 1);
            _filterState.MainDate = targetMonth;
            _filterState.Range = new DateRange(targetMonth, targetMonth.AddMonths(1).AddDays(-1));
        }
    }

    private void FilterStateOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(GoalsCurrentMonthDescription));
    }

    private void SecureModeStateOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            OnPropertyChanged(nameof(IsSecureModeEnabled));
        });
    }

    private void OnFilterDateRangeChangedReceive(object recipient, FilterDateRangeChanged message)
    {
        _ = FetchGoals();
    }

    private void OnGoalListChangedReceive(object recipient, GoalListChanged message)
    {
        _ = FetchGoals();
    }

    private void OnGoalProgressUpdatedReceive(object recipient, GoalProgressUpdated message)
    {
        _ = UpdateGoalProgress();
    }

    public bool IsSecureModeEnabled => _secureModeState.IsEnabled;

    public string GoalsCurrentMonthDescription =>
        $"({DateOnly.FromDateTime(_filterState.MainDate).ToString("MM/yy")})";

    private async Task FetchGoals()
    {
        try
        {
            var currentDate = DateOnly.FromDateTime(_filterState.MainDate);
            var goals = await _queryDispatcher.DispatchAsync(new GetGoalsQuery { FilterDate = currentDate });

            var sortedGoals = goals
                .OrderBy(g => GetGoalSortOrder(g))
                .ThenBy(g => g.GoalType.TypeId)
                .ThenBy(g => g.RefDate)
                .ToList();

            foreach (var entry in GoalEntries)
                entry.Dispose();
            GoalEntries.Clear();
            GoalEntries.AddRange(sortedGoals.Select(goal => new GoalEntryViewModel(goal, _currencySettings.MainFiatCurrency)));

            if (!string.IsNullOrEmpty(_pendingTargetGoalId))
            {
                var pendingTarget = GoalEntries.FirstOrDefault(g => g.Id == _pendingTargetGoalId);
                _pendingTargetGoalId = null;
                if (pendingTarget is not null)
                {
                    SelectedGoal = pendingTarget;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching goals");
        }
    }

    /// <summary>
    /// Updates existing goal entries in place to enable progress animation.
    /// Only adds/removes entries when the goal list changes.
    /// </summary>
    private async Task UpdateGoalProgress()
    {
        try
        {
            var currentDate = DateOnly.FromDateTime(_filterState.MainDate);
            var goals = await _queryDispatcher.DispatchAsync(new GetGoalsQuery { FilterDate = currentDate });

            var goalsDict = goals.ToDictionary(g => g.Id, g => g);

            // Update existing entries in place (this triggers animation)
            foreach (var entry in GoalEntries.ToList())
            {
                if (goalsDict.TryGetValue(entry.Id, out var updatedGoal))
                {
                    entry.UpdateGoal(updatedGoal);
                    goalsDict.Remove(entry.Id);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating goal progress");
        }
    }

    /// <summary>
    /// Returns a sort order value for goals:
    /// 0 = Monthly Open goals
    /// 1 = Yearly Open goals
    /// 2 = Completed goals
    /// 3 = Failed goals
    /// </summary>
    private static int GetGoalSortOrder(GoalDTO goal)
    {
        return goal.State switch
        {
            (int)GoalStates.Open => goal.Period == (int)GoalPeriods.Monthly ? 0 : 1,
            (int)GoalStates.Completed => 2,
            (int)GoalStates.Failed => 3,
            _ => 4
        };
    }

    #region Commands

    [RelayCommand]
    private async Task AddGoal()
    {
        var ownerWindow = GetUserControlOwnerWindow();

        var window =
            (ManageGoalView)await _modalFactory.CreateAsync(ApplicationModalNames.ManageGoal, ownerWindow)!;

        var result = await window.ShowDialogSafeAsync<ManageGoalViewModel.Response?>(ownerWindow!);

        if (result is null)
            return;

        await FetchGoals();
        WeakReferenceMessenger.Default.Send(new GoalListChanged());
    }

    [RelayCommand]
    private async Task EditGoal(GoalEntryViewModel? entry)
    {
        if (entry is null)
            return;

        var ownerWindow = GetUserControlOwnerWindow();

        var window = (ManageGoalView)await _modalFactory.CreateAsync(
            ApplicationModalNames.ManageGoal,
            ownerWindow, entry.Id)!;

        _ = await window.ShowDialogSafeAsync<ManageGoalViewModel.Response?>(ownerWindow!);

        await FetchGoals();
        WeakReferenceMessenger.Default.Send(new GoalListChanged());
    }

    [RelayCommand]
    private async Task RecalculateGoal(GoalEntryViewModel? entry)
    {
        if (entry is null)
            return;

        var result = await _commandDispatcher.DispatchAsync(new RecalculateGoalCommand
        {
            GoalId = entry.Id
        });

        if (result.IsFailure)
        {
            await MessageBoxHelper.ShowErrorAsync(language.Error, result.Error!.Message, GetUserControlOwnerWindow()!);
            return;
        }

        _goalProgressState.MarkAsStale();
        await FetchGoals();
        WeakReferenceMessenger.Default.Send(new GoalListChanged());
    }

    [RelayCommand]
    private async Task ViewSummary(GoalEntryViewModel? entry)
    {
        if (entry is null)
            return;

        var result = await _queryDispatcher.DispatchAsync(
            new GetGoalContributingTransactionsQuery { GoalId = entry.Id });

        if (result.IsFailure)
        {
            await MessageBoxHelper.ShowErrorAsync(language.Error, result.Error!.Message, GetUserControlOwnerWindow()!);
            return; // modal does NOT open on query failure
        }

        // Defense-in-depth: goal types without contributing-transaction semantics return
        // NotSupported. The menu item is hidden for those (CanViewSummary allow-list),
        // but never open the modal for them — it would show a factually wrong empty state.
        if (result.Value is not GoalContributingTransactionsResult.Supported)
            return;

        var ownerWindow = GetUserControlOwnerWindow();
        var modal = (GoalSummaryView)await _modalFactory.CreateAsync(
            ApplicationModalNames.GoalSummary,
            ownerWindow,
            new GoalSummaryViewModel.Request
            {
                GoalName = entry.FriendlyName,
                PeriodLabel = entry.IsYearly ? $"({entry.RefDate:yyyy})" : $"({entry.RefDate:MM/yy})",
                MainCurrencyCode = _currencySettings.MainFiatCurrency,
                Result = result.Value!,
                StrategyUnit = entry.SummaryStrategyUnit
            })!;

        await modal.ShowDialogSafeAsync<GoalSummaryViewModel.Response?>(ownerWindow!);
    }

    [RelayCommand]
    private async Task ToggleAutoRepeat(GoalEntryViewModel? entry)
    {
        if (entry is null)
            return;

        var result = await _commandDispatcher.DispatchAsync(new SetGoalRecurrenceCommand
        {
            GoalId = entry.Id,
            IsRecurring = !entry.IsRecurring
        });

        if (result.IsFailure)
        {
            await MessageBoxHelper.ShowErrorAsync(language.Error, result.Error!.Message, GetUserControlOwnerWindow()!);
            return;
        }

        await FetchGoals();
        WeakReferenceMessenger.Default.Send(new GoalListChanged());
    }

    [RelayCommand]
    private async Task DeleteGoal(GoalEntryViewModel? entry)
    {
        if (entry is null)
            return;

        var confirmed = await MessageBoxHelper.ShowQuestionAsync(
            language.Goals_DeleteConfirm_Title,
            language.Goals_DeleteConfirm_Message,
            GetUserControlOwnerWindow()!);

        if (!confirmed)
            return;

        var result = await _commandDispatcher.DispatchAsync(new DeleteGoalCommand
        {
            GoalId = entry.Id
        });

        if (result.IsFailure)
        {
            await MessageBoxHelper.ShowErrorAsync(language.Error, result.Error!.Message, GetUserControlOwnerWindow()!);
            return;
        }

        await FetchGoals();
        WeakReferenceMessenger.Default.Send(new GoalListChanged());
    }

    [RelayCommand]
    private async Task CopyFromLastMonth()
    {
        try
        {
            var currentDate = DateOnly.FromDateTime(_filterState.MainDate);

            var result = await _commandDispatcher.DispatchAsync(new CopyGoalsFromLastMonthCommand
            {
                CurrentDate = currentDate
            });

            if (result.IsFailure)
            {
                await MessageBoxHelper.ShowErrorAsync(language.Error, result.Error!.Message, GetUserControlOwnerWindow()!);
                return;
            }

            if (result.Value!.CopiedCount > 0)
            {
                await FetchGoals();
                WeakReferenceMessenger.Default.Send(new GoalListChanged());
                _goalProgressState.MarkAsStale();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error copying goals from last month");
        }
    }

    #endregion

    public void Dispose()
    {
        foreach (var entry in GoalEntries)
            entry.Dispose();

        _filterState.PropertyChanged -= FilterStateOnPropertyChanged;
        _secureModeState.PropertyChanged -= SecureModeStateOnPropertyChanged;

        WeakReferenceMessenger.Default.Unregister<FilterDateRangeChanged>(this);
        WeakReferenceMessenger.Default.Unregister<GoalListChanged>(this);
        WeakReferenceMessenger.Default.Unregister<GoalProgressUpdated>(this);
        WeakReferenceMessenger.Default.Unregister<NavigateToAlertTargetMessage>(this);
    }
}
