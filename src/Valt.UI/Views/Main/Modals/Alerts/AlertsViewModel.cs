using System;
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
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Queries;
using Valt.App.Modules.Alerts.Commands.DismissAlert;
using Valt.App.Modules.Alerts.Commands.ResetDismissedAlerts;
using Valt.App.Modules.Alerts.Commands.SnoozeAlert;
using Valt.App.Modules.Alerts.DTOs;
using Valt.App.Modules.Alerts.Queries.GetActiveAlerts;
using Valt.UI.Base;
using Valt.UI.Lang;
using Valt.UI.Services.MessageBoxes;
using Valt.UI.State;
using Valt.UI.State.Events;

namespace Valt.UI.Views.Main.Modals.Alerts;

public partial class AlertsViewModel : ValtModalViewModel, IDisposable
{
    public sealed record Response(AlertDTO? SelectedAlert);

    private readonly IQueryDispatcher _queryDispatcher = null!;
    private readonly ICommandDispatcher _commandDispatcher = null!;
    private readonly SecureModeState _secureModeState = null!;
    private readonly ILogger<AlertsViewModel> _logger = null!;
    private readonly Lock _loadAlertsLock = new();
    private CancellationTokenSource? _loadAlertsCts;

    [ObservableProperty] private bool _showSnoozedAndDismissed;
    [ObservableProperty] private bool _isEmpty;

    public AvaloniaList<AlertItemViewModel> Alerts { get; } = new();

    /// <summary>
    /// Design-time constructor
    /// </summary>
    public AlertsViewModel()
    {
        if (!Design.IsDesignMode) return;

        Alerts.Add(new AlertItemViewModel(new AlertDTO
        {
            AlertKey = "loan:sample:1",
            Fingerprint = "critical",
            Category = AlertCategory.BtcLoan,
            Severity = AlertSeverity.Critical,
            Title = "B2X Loan LTV approaching liquidation",
            Message = "Current LTV is 78.5%, approaching 80.0% liquidation threshold.",
            SafeModeMessage = "Loan LTV requires attention.",
            TargetTab = "Assets",
            TargetEntityId = "loan-1",
            Kind = AlertKind.LoanLtvDanger,
            SubjectName = "B2X Loan",
            MetricValue = 78.5m
        }, isSecureMode: false));

        Alerts.Add(new AlertItemViewModel(new AlertDTO
        {
            AlertKey = "expense:sample:2",
            Fingerprint = "warning",
            Category = AlertCategory.FixedExpense,
            Severity = AlertSeverity.Warning,
            Title = "Internet bill due tomorrow",
            Message = "R$ 150.00 due on 28/12.",
            SafeModeMessage = "Fixed expense due tomorrow.",
            TargetTab = "Transactions",
            TargetEntityId = "fe-1",
            Kind = AlertKind.FixedExpenseDueToday,
            SubjectName = "Internet",
            MetricValue = 150m,
            CurrencyCode = "BRL"
        }, isSecureMode: false));
    }

    public AlertsViewModel(
        IQueryDispatcher queryDispatcher,
        ICommandDispatcher commandDispatcher,
        SecureModeState secureModeState,
        ILogger<AlertsViewModel> logger)
    {
        _queryDispatcher = queryDispatcher;
        _commandDispatcher = commandDispatcher;
        _secureModeState = secureModeState;
        _logger = logger;

        WeakReferenceMessenger.Default.Register<SecureModeChanged>(this, (_, message) =>
        {
            if (Application.Current is null || Dispatcher.UIThread.CheckAccess())
            {
                ApplySecureMode(message.IsEnabled);
            }
            else
            {
                Dispatcher.UIThread.Post(() => ApplySecureMode(message.IsEnabled));
            }
        });
    }

    public override async Task OnBindParameterAsync()
    {
        await LoadAlertsAsync();
    }

    public async Task LoadAlertsAsync()
    {
        CancellationTokenSource cts;
        lock (_loadAlertsLock)
        {
            _loadAlertsCts?.Cancel();
            _loadAlertsCts?.Dispose();
            _loadAlertsCts = new CancellationTokenSource();
            cts = _loadAlertsCts;
        }

        var token = cts.Token;

        try
        {
            var dtos = await _queryDispatcher.DispatchAsync(
                new GetActiveAlertsQuery(ShowSnoozedAndDismissed, ShowSnoozedAndDismissed), token);

            if (token.IsCancellationRequested)
                return;

            var sorted = dtos
                .Select(dto => new AlertItemViewModel(dto, _secureModeState.IsEnabled))
                .OrderByDescending(vm => vm.Dto.Severity)
                .ThenBy(vm => vm.Dto.Category)
                .ThenBy(vm => vm.Title, StringComparer.CurrentCulture)
                .ToList();

            Alerts.Clear();
            Alerts.AddRange(sorted);
            IsEmpty = Alerts.Count == 0;
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer load or disposed
        }
    }

    partial void OnShowSnoozedAndDismissedChanged(bool value)
    {
        _ = LoadAlertsSafeAsync();
    }

    private async Task LoadAlertsSafeAsync()
    {
        try
        {
            await LoadAlertsAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to reload alerts");
        }
    }

    [RelayCommand]
    private void GoToItem(AlertItemViewModel? item)
    {
        if (item is null)
            return;

        CloseDialog?.Invoke(new Response(item.Dto));
    }

    [RelayCommand]
    private async Task Snooze24h(AlertItemViewModel? item)
    {
        if (item is null)
            return;

        await ExecuteAcknowledgeCommandAsync(new SnoozeAlertCommand
        {
            AlertKey = item.Dto.AlertKey,
            Fingerprint = item.Dto.Fingerprint,
            Hours = 24
        });
    }

    [RelayCommand]
    private async Task Snooze7d(AlertItemViewModel? item)
    {
        if (item is null)
            return;

        await ExecuteAcknowledgeCommandAsync(new SnoozeAlertCommand
        {
            AlertKey = item.Dto.AlertKey,
            Fingerprint = item.Dto.Fingerprint,
            Hours = 168
        });
    }

    [RelayCommand]
    private async Task Dismiss(AlertItemViewModel? item)
    {
        if (item is null)
            return;

        await ExecuteAcknowledgeCommandAsync(new DismissAlertCommand
        {
            AlertKey = item.Dto.AlertKey,
            Fingerprint = item.Dto.Fingerprint
        });
    }

    [RelayCommand]
    private async Task ResetDismissedAlerts()
    {
        await ExecuteAcknowledgeCommandAsync(new ResetDismissedAlertsCommand());
    }

    [RelayCommand]
    private void Close()
    {
        if (CloseDialog is not null)
        {
            CloseDialog.Invoke(new Response(null));
        }
        else
        {
            CloseWindow?.Invoke();
        }
    }

    private async Task ExecuteAcknowledgeCommandAsync(ICommand command)
    {
        var result = await _commandDispatcher.DispatchAsync(command);
        if (result.IsFailure)
        {
            var message = result.Error?.Message ?? language.Error;
            _logger.LogWarning("Alerts command {CommandType} failed: {Error}", command.GetType().Name, message);
            if (OwnerWindow is not null)
            {
                await MessageBoxHelper.ShowErrorAsync(language.Error, message, OwnerWindow);
            }
            return;
        }

        await LoadAlertsAsync();
    }

    private void ApplySecureMode(bool isEnabled)
    {
        foreach (var item in Alerts)
        {
            item.SetSecureMode(isEnabled);
        }
    }

    public void Dispose()
    {
        lock (_loadAlertsLock)
        {
            _loadAlertsCts?.Cancel();
            _loadAlertsCts?.Dispose();
            _loadAlertsCts = null;
        }

        WeakReferenceMessenger.Default.UnregisterAll(this);
    }
}
