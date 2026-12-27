using System.Globalization;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Valt.App.Kernel;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Queries;
using Valt.App.Modules.Alerts.Commands.DismissAlert;
using Valt.App.Modules.Alerts.Commands.ResetDismissedAlerts;
using Valt.App.Modules.Alerts.Commands.SnoozeAlert;
using Valt.App.Modules.Alerts.DTOs;
using Valt.App.Modules.Alerts.Queries.GetActiveAlerts;
using Valt.UI.State;
using Valt.UI.State.Events;
using Valt.UI.Views.Main.Modals.Alerts;

namespace Valt.Tests.UI.Screens;

[TestFixture]
public class AlertsViewModelTests
{
    private IQueryDispatcher _queryDispatcher = null!;
    private ICommandDispatcher _commandDispatcher = null!;
    private SecureModeState _secureModeState = null!;
    private ILogger<AlertsViewModel> _logger = null!;

    [SetUp]
    public void SetUp()
    {
        WeakReferenceMessenger.Default.Reset();
        _queryDispatcher = Substitute.For<IQueryDispatcher>();
        _commandDispatcher = Substitute.For<ICommandDispatcher>();
        _secureModeState = new SecureModeState();
        _logger = Substitute.For<ILogger<AlertsViewModel>>();
    }

    [TearDown]
    public void TearDown()
    {
        WeakReferenceMessenger.Default.Reset();
    }

    private AlertsViewModel CreateViewModel() =>
        new(_queryDispatcher, _commandDispatcher, _secureModeState, _logger);

    private static AlertDTO MakeAlert(
        string key,
        AlertSeverity severity,
        AlertCategory category,
        string message = "Sensitive $1,234.56",
        string safeMessage = "Safe mode alert",
        bool isSnoozed = false,
        DateTime? snoozedUntil = null,
        bool isDismissed = false) =>
        new()
        {
            AlertKey = key,
            Fingerprint = $"fp:{key}",
            Category = category,
            Severity = severity,
            Title = $"Title {key}",
            Message = message,
            SafeModeMessage = safeMessage,
            TargetTab = category is AlertCategory.FixedExpense or AlertCategory.DecreasingGoal
                ? "Transactions"
                : "Assets",
            TargetEntityId = $"entity-{key}",
            IsSnoozed = isSnoozed,
            SnoozedUntil = snoozedUntil,
            IsDismissed = isDismissed
        };

    [Test]
    public async Task LoadAlertsAsync_SortsBySeverityDescThenCategoryAsc_AndSetsIsEmpty()
    {
        var infoLoan = MakeAlert("1", AlertSeverity.Info, AlertCategory.BtcLoan);
        var critGoal = MakeAlert("2", AlertSeverity.Critical, AlertCategory.DecreasingGoal);
        var critLoan = MakeAlert("3", AlertSeverity.Critical, AlertCategory.BtcLoan);
        var warnExpense = MakeAlert("4", AlertSeverity.Warning, AlertCategory.FixedExpense);

        _queryDispatcher.DispatchAsync(Arg.Any<GetActiveAlertsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<AlertDTO>>(new[] { infoLoan, critGoal, critLoan, warnExpense }));

        using var vm = CreateViewModel();
        await vm.LoadAlertsAsync();

        Assert.That(vm.IsEmpty, Is.False);
        Assert.That(vm.Alerts.Select(a => a.Dto.AlertKey).ToArray(),
            Is.EqualTo(new[] { "3", "2", "4", "1" }));

        _queryDispatcher.DispatchAsync(Arg.Any<GetActiveAlertsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<AlertDTO>>(Array.Empty<AlertDTO>()));

        await vm.LoadAlertsAsync();
        Assert.That(vm.IsEmpty, Is.True);
        Assert.That(vm.Alerts, Is.Empty);
    }

    [Test]
    public async Task SecureMode_RedactsDisplayMessage_AndReactsLiveToSecureModeChanged()
    {
        _secureModeState.IsEnabled = true;
        var alert = MakeAlert("1", AlertSeverity.Warning, AlertCategory.BtcLoan,
            message: "Debt $50,000", safeMessage: "Loan requires attention");

        _queryDispatcher.DispatchAsync(Arg.Any<GetActiveAlertsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<AlertDTO>>(new[] { alert }));

        using var vm = CreateViewModel();
        await vm.LoadAlertsAsync();

        Assert.That(vm.Alerts[0].DisplayMessage, Is.EqualTo("Loan requires attention"));

        _secureModeState.IsEnabled = false;
        WeakReferenceMessenger.Default.Send(new SecureModeChanged(false));
        Assert.That(vm.Alerts[0].DisplayMessage, Is.EqualTo("Debt $50,000"));

        _secureModeState.IsEnabled = true;
        WeakReferenceMessenger.Default.Send(new SecureModeChanged(true));
        Assert.That(vm.Alerts[0].DisplayMessage, Is.EqualTo("Loan requires attention"));

        await _queryDispatcher.Received(1)
            .DispatchAsync(Arg.Any<GetActiveAlertsQuery>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Snooze24hAndSnooze7d_DispatchSnoozeAlertCommandWithExpectedHours_AndReload()
    {
        var alert = MakeAlert("1", AlertSeverity.Warning, AlertCategory.FixedExpense);
        _queryDispatcher.DispatchAsync(Arg.Any<GetActiveAlertsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<AlertDTO>>(new[] { alert }));
        _commandDispatcher.DispatchAsync(Arg.Any<ICommand>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));

        using var vm = CreateViewModel();
        await vm.LoadAlertsAsync();

        await vm.Snooze24hCommand.ExecuteAsync(vm.Alerts[0]);
        await _commandDispatcher.Received(1).DispatchAsync(
            Arg.Is<SnoozeAlertCommand>(c =>
                c.AlertKey == "1" && c.Fingerprint == "fp:1" && c.Hours == 24),
            Arg.Any<CancellationToken>());

        await vm.Snooze7dCommand.ExecuteAsync(vm.Alerts[0]);
        await _commandDispatcher.Received(1).DispatchAsync(
            Arg.Is<SnoozeAlertCommand>(c =>
                c.AlertKey == "1" && c.Fingerprint == "fp:1" && c.Hours == 168),
            Arg.Any<CancellationToken>());

        await _queryDispatcher.Received(3)
            .DispatchAsync(Arg.Any<GetActiveAlertsQuery>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task DismissAndResetDismissed_DispatchExpectedCommands_AndReload()
    {
        var alert = MakeAlert("1", AlertSeverity.Critical, AlertCategory.LeveragedPosition);
        _queryDispatcher.DispatchAsync(Arg.Any<GetActiveAlertsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<AlertDTO>>(new[] { alert }));
        _commandDispatcher.DispatchAsync(Arg.Any<ICommand>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));

        using var vm = CreateViewModel();
        await vm.LoadAlertsAsync();

        await vm.DismissCommand.ExecuteAsync(vm.Alerts[0]);
        await _commandDispatcher.Received(1).DispatchAsync(
            Arg.Is<DismissAlertCommand>(c => c.AlertKey == "1" && c.Fingerprint == "fp:1"),
            Arg.Any<CancellationToken>());

        await vm.ResetDismissedAlertsCommand.ExecuteAsync(null);
        await _commandDispatcher.Received(1).DispatchAsync(
            Arg.Any<ResetDismissedAlertsCommand>(),
            Arg.Any<CancellationToken>());

        await _queryDispatcher.Received(3)
            .DispatchAsync(Arg.Any<GetActiveAlertsQuery>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task ShowSnoozedAndDismissed_ReQueriesWithFlags_AndMarksMutedItems()
    {
        var active = MakeAlert("1", AlertSeverity.Warning, AlertCategory.BtcLoan);
        var snoozed = MakeAlert("2", AlertSeverity.Info, AlertCategory.FixedExpense,
            isSnoozed: true, snoozedUntil: DateTime.UtcNow.AddHours(12));
        var dismissed = MakeAlert("3", AlertSeverity.Warning, AlertCategory.DecreasingGoal,
            isDismissed: true);

        _queryDispatcher.DispatchAsync(
                Arg.Is<GetActiveAlertsQuery>(q => !q.IncludeSnoozed && !q.IncludeDismissed),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<AlertDTO>>(new[] { active }));

        _queryDispatcher.DispatchAsync(
                Arg.Is<GetActiveAlertsQuery>(q => q.IncludeSnoozed && q.IncludeDismissed),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<AlertDTO>>(new[] { active, snoozed, dismissed }));

        using var vm = CreateViewModel();
        vm.ShowSnoozedAndDismissed = true;
        await Task.Delay(50);

        await _queryDispatcher.Received(1).DispatchAsync(
            Arg.Is<GetActiveAlertsQuery>(q => q.IncludeSnoozed && q.IncludeDismissed),
            Arg.Any<CancellationToken>());

        var snoozedItem = vm.Alerts.Single(a => a.Dto.AlertKey == "2");
        var dismissedItem = vm.Alerts.Single(a => a.Dto.AlertKey == "3");
        var activeItem = vm.Alerts.Single(a => a.Dto.AlertKey == "1");

        Assert.That(activeItem.CanAcknowledge, Is.True);
        Assert.That(activeItem.CardOpacity, Is.EqualTo(1.0));
        Assert.That(snoozedItem.CanAcknowledge, Is.False);
        Assert.That(snoozedItem.CardOpacity, Is.EqualTo(0.65));
        Assert.That(dismissedItem.CanAcknowledge, Is.False);
        Assert.That(dismissedItem.CardOpacity, Is.EqualTo(0.65));
    }

    [Test]
    public async Task GoToItemCommand_ClosesDialogWithSelectedAlert()
    {
        var alert = MakeAlert("1", AlertSeverity.Critical, AlertCategory.BtcLoan);
        _queryDispatcher.DispatchAsync(Arg.Any<GetActiveAlertsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<AlertDTO>>(new[] { alert }));

        using var vm = CreateViewModel();
        AlertsViewModel.Response? captured = null;
        vm.CloseDialog = result => captured = result as AlertsViewModel.Response;

        await vm.LoadAlertsAsync();
        vm.GoToItemCommand.Execute(vm.Alerts[0]);

        Assert.That(captured, Is.Not.Null);
        Assert.That(captured!.SelectedAlert, Is.EqualTo(alert));
    }

    [TestCase("pt-BR", "Ledn LTV em Perigo", "O LTV do empréstimo BTC 'Ledn'", "está na zona de Perigo")]
    [TestCase("es", "Ledn LTV en Peligro", "El LTV del préstamo BTC 'Ledn'", "está en zona de Peligro")]
    public void AlertItemViewModel_FormatsLocalizedTitleMessageAndSafeMode_ForLoanLtvDanger(
        string cultureName,
        string expectedTitle,
        string expectedMessageFragment,
        string expectedSafeFragment)
    {
        var originalCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
            var dto = new AlertDTO
            {
                AlertKey = "LoanLtv:1",
                Fingerprint = "LoanLtv:Danger",
                Category = AlertCategory.BtcLoan,
                Severity = AlertSeverity.Critical,
                Title = "English Title",
                Message = "English Message",
                SafeModeMessage = "English Safe",
                TargetTab = "Assets",
                TargetEntityId = "1",
                Kind = AlertKind.LoanLtvDanger,
                SubjectName = "Ledn",
                MetricValue = 82.5m
            };

            var vm = new AlertItemViewModel(dto, isSecureMode: false);
            Assert.Multiple(() =>
            {
                Assert.That(vm.Title, Is.EqualTo(expectedTitle));
                Assert.That(vm.DisplayMessage, Does.Contain(expectedMessageFragment));
            });

            vm.SetSecureMode(true);
            Assert.That(vm.DisplayMessage, Does.Contain(expectedSafeFragment));
            Assert.That(vm.DisplayMessage, Does.Not.Contain("82"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = originalCulture;
        }
    }

    [TestCase("pt-BR")]
    [TestCase("es")]
    public void AlertItemViewModel_FormatsLocalizedMessages_AcrossAllAlertKinds(string cultureName)
    {
        var originalCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);

            var dueSoon = new AlertItemViewModel(new AlertDTO
            {
                AlertKey = "repay:1",
                Fingerprint = "LoanRepayment:DueSoon",
                Category = AlertCategory.BtcLoan,
                Severity = AlertSeverity.Warning,
                Title = "EN",
                Message = "EN",
                SafeModeMessage = "EN",
                TargetTab = "Assets",
                TargetEntityId = "1",
                Kind = AlertKind.LoanRepaymentDueSoon,
                SubjectName = "Strike",
                DaysCount = 3
            }, false);

            var leverage = new AlertItemViewModel(new AlertDTO
            {
                AlertKey = "lev:1",
                Fingerprint = "LeverageRisk:AtRisk",
                Category = AlertCategory.LeveragedPosition,
                Severity = AlertSeverity.Critical,
                Title = "EN",
                Message = "EN",
                SafeModeMessage = "EN",
                TargetTab = "Assets",
                TargetEntityId = "1",
                Kind = AlertKind.LeveragedPositionAtRisk,
                SubjectName = "BTC 5x",
                MetricValue = 4.2m
            }, false);

            var lp = new AlertItemViewModel(new AlertDTO
            {
                AlertKey = "lp:1",
                Fingerprint = "LiquidityPool:BelowRange",
                Category = AlertCategory.LiquidityPool,
                Severity = AlertSeverity.Warning,
                Title = "EN",
                Message = "EN",
                SafeModeMessage = "EN",
                TargetTab = "Assets",
                TargetEntityId = "1",
                Kind = AlertKind.LiquidityPoolBelowRange,
                SubjectName = "WBTC/USDC"
            }, false);

            var expense = new AlertItemViewModel(new AlertDTO
            {
                AlertKey = "fe:1",
                Fingerprint = "Expense:DueToday",
                Category = AlertCategory.FixedExpense,
                Severity = AlertSeverity.Info,
                Title = "EN",
                Message = "EN",
                SafeModeMessage = "EN",
                TargetTab = "Transactions",
                TargetEntityId = "1",
                Kind = AlertKind.FixedExpenseDueToday,
                SubjectName = "Internet",
                MetricValue = 150m,
                CurrencyCode = "BRL"
            }, false);

            var goal = new AlertItemViewModel(new AlertDTO
            {
                AlertKey = "goal:1",
                Fingerprint = "Goal:Failed",
                Category = AlertCategory.DecreasingGoal,
                Severity = AlertSeverity.Warning,
                Title = "EN",
                Message = "EN",
                SafeModeMessage = "EN",
                TargetTab = "Transactions",
                TargetEntityId = "1",
                Kind = AlertKind.DecreasingGoalFailed,
                GoalKind = AlertGoalKind.ReduceExpenseCategory,
                SubjectName = "Dining",
                MetricValue = 110m
            }, false);

            Assert.Multiple(() =>
            {
                Assert.That(dueSoon.Title, Is.Not.EqualTo("EN").And.Contain("Strike"));
                Assert.That(dueSoon.DisplayMessage, Is.Not.EqualTo("EN").And.Contain("3"));

                Assert.That(leverage.Title, Is.Not.EqualTo("EN").And.Contain("BTC 5x"));
                Assert.That(leverage.DisplayMessage, Is.Not.EqualTo("EN").And.Contain("BTC 5x"));

                Assert.That(lp.Title, Is.Not.EqualTo("EN").And.Contain("WBTC/USDC"));
                Assert.That(lp.DisplayMessage, Is.Not.EqualTo("EN").And.Contain("WBTC/USDC"));

                Assert.That(expense.Title, Is.Not.EqualTo("EN").And.Contain("Internet"));
                Assert.That(expense.DisplayMessage, Is.Not.EqualTo("EN").And.Contain("BRL"));

                Assert.That(goal.Title, Is.Not.EqualTo("EN").And.Contain("Dining"));
                Assert.That(goal.DisplayMessage, Is.Not.EqualTo("EN").And.Contain("110"));
            });

            expense.SetSecureMode(true);
            goal.SetSecureMode(true);
            Assert.Multiple(() =>
            {
                Assert.That(expense.DisplayMessage, Is.Not.EqualTo("EN").And.Not.Contain("BRL"));
                Assert.That(goal.DisplayMessage, Is.Not.EqualTo("EN").And.Not.Contain("110"));
            });
        }
        finally
        {
            CultureInfo.CurrentUICulture = originalCulture;
        }
    }

    [Test]
    public void AlertItemViewModel_FallsBackToDtoStrings_WhenKindIsNone()
    {
        var dto = MakeAlert("legacy", AlertSeverity.Info, AlertCategory.BtcLoan,
            message: "Raw message", safeMessage: "Raw safe");

        var vm = new AlertItemViewModel(dto, isSecureMode: false);
        Assert.Multiple(() =>
        {
            Assert.That(vm.Title, Is.EqualTo("Title legacy"));
            Assert.That(vm.DisplayMessage, Is.EqualTo("Raw message"));
        });

        vm.SetSecureMode(true);
        Assert.That(vm.DisplayMessage, Is.EqualTo("Raw safe"));
    }
}
