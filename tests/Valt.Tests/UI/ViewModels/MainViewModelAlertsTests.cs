using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Notifications;
using Valt.App.Kernel.Queries;
using Valt.App.Modules.Alerts.DTOs;
using Valt.App.Modules.Alerts.Queries.GetActiveAlerts;
using Valt.Core.Kernel.Abstractions.Time;
using Valt.Infra.DataAccess;
using Valt.Infra.Kernel.BackgroundJobs;
using Valt.Infra.Mcp.Server;
using Valt.Infra.Services.CsvExport;
using Valt.Infra.Settings;
using Valt.UI.Lang;
using Valt.UI.Services;
using Valt.UI.Services.BitcoinQuotes;
using Valt.UI.Services.LocalStorage;
using Valt.UI.State;
using Valt.UI.State.Events;
using Valt.UI.UserControls;
using Valt.UI.Views;
using Valt.UI.Views.Main;
using Valt.UI.Views.Main.Controls;
using Valt.UI.Views.Main.Modals.Alerts;
using Valt.UI.Views.Main.Tabs.Transactions;

namespace Valt.Tests.UI.ViewModels;

[TestFixture]
public class MainViewModelAlertsTests
{
    private IPageFactory _pageFactory = null!;
    private IModalLauncher _modalLauncher = null!;
    private IQueryDispatcher _queryDispatcher = null!;
    private ICommandDispatcher _commandDispatcher = null!;
    private ILocalDatabase _localDb = null!;
    private INotificationPublisher _notificationPublisher = null!;
    private MainViewModel _vm = null!;

    [SetUp]
    public void SetUp()
    {
        WeakReferenceMessenger.Default.Reset();
        _pageFactory = Substitute.For<IPageFactory>();
        _modalLauncher = Substitute.For<IModalLauncher>();
        _queryDispatcher = Substitute.For<IQueryDispatcher>();
        _commandDispatcher = Substitute.For<ICommandDispatcher>();
        _localDb = Substitute.For<ILocalDatabase>();
        _localDb.HasDatabaseOpen.Returns(false);
        _notificationPublisher = Substitute.For<INotificationPublisher>();

        _queryDispatcher.DispatchAsync(Arg.Any<GetActiveAlertsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<AlertDTO>>(Array.Empty<AlertDTO>()));

        var currencySettings = new CurrencySettings(_localDb, _notificationPublisher);
        var displaySettings = new DisplaySettings(_localDb, _notificationPublisher);

        _vm = new MainViewModel(
            _pageFactory,
            _modalLauncher,
            Substitute.For<IDatabaseLifecycleService>(),
            currencySettings,
            new BackgroundJobManager(Array.Empty<IBackgroundJob>()),
            new LiveRatesViewModel(),
            new UpdateIndicatorViewModel(),
            null!,
            Substitute.For<ICsvExportService>(),
            Substitute.For<IClock>(),
            Substitute.For<ILogger<MainViewModel>>(),
            new SecureModeState(),
            null!,
            new McpServerState(),
            displaySettings,
            new TabRefreshState(),
            Substitute.For<ILocalStorageService>(),
            null!,
            new FilterState(),
            Substitute.For<IBitcoinQuoteProvider>(),
            _commandDispatcher,
            _queryDispatcher);
    }

    [TearDown]
    public void TearDown()
    {
        _vm.Dispose();
        _localDb.Dispose();
        WeakReferenceMessenger.Default.Reset();
    }

    private static AlertDTO MakeAlert(string key, AlertSeverity severity, AlertCategory category = AlertCategory.BtcLoan, string targetTab = "Assets") =>
        new()
        {
            AlertKey = key,
            Fingerprint = $"fp:{key}",
            Category = category,
            Severity = severity,
            Title = $"Alert {key}",
            Message = $"Msg {key}",
            SafeModeMessage = $"Safe {key}",
            TargetTab = targetTab,
            TargetEntityId = $"entity-{key}"
        };

    [Test]
    public async Task ScheduleAlertRefresh_WhenDatabaseClosed_DoesNotQuery()
    {
        _vm.HasDatabaseOpen = false;
        _vm.ScheduleAlertRefresh();

        await Task.Delay(400);

        await _queryDispatcher.DidNotReceive()
            .DispatchAsync(Arg.Any<GetActiveAlertsQuery>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task RefreshActiveAlertsAsync_UpdatesCountBadgeCapTooltipAndSeverity()
    {
        _vm.HasDatabaseOpen = true;
        var alerts = new[]
        {
            MakeAlert("1", AlertSeverity.Info),
            MakeAlert("2", AlertSeverity.Critical),
            MakeAlert("3", AlertSeverity.Warning)
        };
        _queryDispatcher.DispatchAsync(Arg.Any<GetActiveAlertsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<AlertDTO>>(alerts));

        await _vm.RefreshActiveAlertsAsync();

        Assert.That(_vm.ActiveAlertCount, Is.EqualTo(3));
        Assert.That(_vm.HasActiveAlerts, Is.True);
        Assert.That(_vm.ActiveAlertBadgeText, Is.EqualTo("3"));
        Assert.That(_vm.AlertsTooltip, Is.EqualTo(string.Format(language.Main_Alerts_Tooltip_Count, 3)));
        Assert.That(_vm.HighestAlertSeverity, Is.EqualTo(AlertSeverity.Critical));
        Assert.That(_vm.IsCriticalAlert, Is.True);
        Assert.That(_vm.IsWarningAlert, Is.False);
        Assert.That(_vm.IsInfoAlert, Is.False);

        // Zero alerts hides badge
        _queryDispatcher.DispatchAsync(Arg.Any<GetActiveAlertsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<AlertDTO>>(Array.Empty<AlertDTO>()));
        await _vm.RefreshActiveAlertsAsync();

        Assert.That(_vm.ActiveAlertCount, Is.EqualTo(0));
        Assert.That(_vm.HasActiveAlerts, Is.False);
        Assert.That(_vm.AlertsTooltip, Is.EqualTo(language.Main_Alerts_Tooltip_Empty));
        Assert.That(_vm.HighestAlertSeverity, Is.Null);

        // 105 alerts caps badge text at 99+
        var manyAlerts = Enumerable.Range(1, 105)
            .Select(i => MakeAlert(i.ToString(), AlertSeverity.Warning))
            .ToArray();
        _queryDispatcher.DispatchAsync(Arg.Any<GetActiveAlertsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<AlertDTO>>(manyAlerts));
        await _vm.RefreshActiveAlertsAsync();

        Assert.That(_vm.ActiveAlertCount, Is.EqualTo(105));
        Assert.That(_vm.ActiveAlertBadgeText, Is.EqualTo("99+"));
        Assert.That(_vm.IsWarningAlert, Is.True);
    }

    [Test]
    public async Task MessengerEvents_TriggerDebouncedRefresh()
    {
        _vm.HasDatabaseOpen = true;

        WeakReferenceMessenger.Default.Send(new TransactionListChanged());
        WeakReferenceMessenger.Default.Send(new GoalListChanged());
        WeakReferenceMessenger.Default.Send(new RatesUpdated());
        WeakReferenceMessenger.Default.Send(new LoanStateUpdatedMessage());
        WeakReferenceMessenger.Default.Send(new AssetSummaryUpdatedMessage());
        WeakReferenceMessenger.Default.Send(new SecureModeChanged(true));

        await Task.Delay(450);

        await _queryDispatcher.Received(1)
            .DispatchAsync(Arg.Any<GetActiveAlertsQuery>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task OpenAlertsCommand_OpensModalAndNavigatesToSelectedAlertTarget()
    {
        _vm.HasDatabaseOpen = true;
        var selected = MakeAlert("42", AlertSeverity.Warning, AlertCategory.BtcLoan, "Assets");
        _modalLauncher.ShowAsync<AlertsViewModel, AlertsViewModel.Response?>(
                ApplicationModalNames.Alerts,
                Arg.Any<Avalonia.Controls.Window>(),
                Arg.Any<Action<AlertsViewModel>?>(),
                Arg.Any<object?>())
            .Returns(Task.FromResult<AlertsViewModel.Response?>(new AlertsViewModel.Response(selected)));

        NavigateToAlertTargetMessage? received = null;
        WeakReferenceMessenger.Default.Register<NavigateToAlertTargetMessage>(this, (_, msg) => received = msg);

        await _vm.OpenAlertsCommand.ExecuteAsync(null);

        _pageFactory.Received(1).Create(MainViewTabNames.AssetsPageContent);
        Assert.That(received, Is.Not.Null);
        Assert.That(received!.Category, Is.EqualTo(AlertCategory.BtcLoan));
        Assert.That(received.TargetEntityId, Is.EqualTo("entity-42"));
    }
}
