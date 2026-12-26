using LiteDB;
using NSubstitute;
using Valt.App.Modules.Alerts.Commands.DismissAlert;
using Valt.App.Modules.Alerts.Commands.ResetDismissedAlerts;
using Valt.App.Modules.Alerts.Commands.SnoozeAlert;
using Valt.App.Modules.Alerts.Contracts;
using Valt.App.Modules.Alerts.DTOs;
using Valt.App.Modules.Alerts.Queries.GetActiveAlerts;
using Valt.App.Modules.Assets.Contracts;
using Valt.App.Modules.Assets.DTOs;
using Valt.App.Modules.Budget.FixedExpenses.Contracts;
using Valt.App.Modules.Budget.FixedExpenses.Queries.GetFixedExpensesOfMonth;
using Valt.App.Modules.Goals.Contracts;
using Valt.App.Modules.Goals.DTOs;
using Valt.Core.Modules.Assets;
using Valt.Infra.Modules.Alerts;
using Valt.Tests.Builders;

namespace Valt.Tests.Alerts;

[TestFixture]
public class AlertAcknowledgementTests : DatabaseTest
{
    private IAlertAcknowledgementRepository _repository = null!;
    private IAlertAcknowledgementQueries _queries = null!;
    private IAssetQueries _mockAssetQueries = null!;
    private IFixedExpenseQueries _fixedExpenseQueries = null!;
    private IGoalQueries _mockGoalQueries = null!;
    private IAlertSettings _settings = null!;

    private static readonly DateTime FixedUtcNow = new(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public new void SetUp()
    {
        _localDatabase.GetAlertAcknowledgements().DeleteAll();
        _repository = new AlertAcknowledgementRepository(_localDatabase);
        _queries = new AlertAcknowledgementQueries(_localDatabase);

        _mockAssetQueries = Substitute.For<IAssetQueries>();
        _fixedExpenseQueries = Substitute.For<IFixedExpenseQueries>();
        _mockGoalQueries = Substitute.For<IGoalQueries>();
        _settings = Substitute.For<IAlertSettings>();

        _mockAssetQueries.GetAllAsync().Returns(Array.Empty<AssetDTO>());
        _fixedExpenseQueries.GetFixedExpensesOfMonthAsync(Arg.Any<DateOnly>())
            .Returns(Array.Empty<FixedExpenseEntryDTO>());
        _mockGoalQueries.GetGoalsAsync(Arg.Any<DateOnly?>())
            .Returns(Array.Empty<GoalDTO>());

        _settings.EnableLoanAlerts.Returns(true);
        _settings.EnableLeverageAlerts.Returns(true);
        _settings.EnableLiquidityPoolAlerts.Returns(true);
        _settings.EnableFixedExpenseAlerts.Returns(true);
        _settings.EnableGoalAlerts.Returns(true);
        _settings.LoanRepaymentLeadDays.Returns(7);
        _settings.DecreasingGoalWarningPercent.Returns(80);
    }

    private GetActiveAlertsHandler CreateQueryHandler(DateTime utcNow) =>
        new(_mockAssetQueries, _fixedExpenseQueries, _mockGoalQueries, _queries, _settings, new FakeClock(utcNow));

    private static AssetDTO CreateWarningLoan(
        string id = "loan-1",
        string name = "Ledn",
        LoanHealthStatus health = LoanHealthStatus.Warning) => new()
    {
        Id = id,
        Name = name,
        AssetTypeId = (int)AssetTypes.BtcLoan,
        AssetTypeName = "BTC Loan",
        Icon = "bank",
        IncludeInNetWorth = true,
        Visible = true,
        LastPriceUpdateAt = FixedUtcNow,
        CreatedAt = FixedUtcNow,
        DisplayOrder = 0,
        CurrentPrice = 0m,
        CurrentValue = 0m,
        CurrencyCode = "USD",
        LoanStatusId = (int)LoanStatus.Active,
        LoanHealthStatusId = (int)health,
        CurrentLtv = health == LoanHealthStatus.Danger ? 85m : 68m
    };

    [TestCase(24)]
    [TestCase(168)]
    public async Task SnoozeAlertCommand_PersistsSnoozedUntil_AndSuppressesBeforeExpiry(int hours)
    {
        var clock = new FakeClock(FixedUtcNow);
        var handler = new SnoozeAlertHandler(new SnoozeAlertValidator(), _repository, clock);

        var result = await handler.HandleAsync(new SnoozeAlertCommand
        {
            AlertKey = "LoanLtv:loan-1",
            Fingerprint = "LoanLtv:Warning",
            Hours = hours
        });

        Assert.That(result.IsSuccess, Is.True);

        var stored = await _queries.GetByKeyAsync("LoanLtv:loan-1");
        Assert.That(stored, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(stored!.IsDismissed, Is.False);
            Assert.That(stored.SnoozedUntilUtc, Is.EqualTo(FixedUtcNow.AddHours(hours)));
            Assert.That(stored.Fingerprint, Is.EqualTo("LoanLtv:Warning"));
        });

        _mockAssetQueries.GetAllAsync().Returns(new[] { CreateWarningLoan() });

        var activeDuringSnooze = await CreateQueryHandler(FixedUtcNow.AddHours(hours).AddSeconds(-1))
            .HandleAsync(new GetActiveAlertsQuery());

        Assert.That(activeDuringSnooze, Is.Empty);
    }

    [Test]
    public async Task SnoozeAlert_AtExactExpiryAndAfter_ResurfacesAlertWithIsSnoozedFalse()
    {
        var clock = new FakeClock(FixedUtcNow);
        var snoozeHandler = new SnoozeAlertHandler(new SnoozeAlertValidator(), _repository, clock);

        await snoozeHandler.HandleAsync(new SnoozeAlertCommand
        {
            AlertKey = "LoanLtv:loan-1",
            Fingerprint = "LoanLtv:Warning",
            Hours = 24
        });

        _mockAssetQueries.GetAllAsync().Returns(new[] { CreateWarningLoan() });

        var expiryUtc = FixedUtcNow.AddHours(24);
        var atExpiry = await CreateQueryHandler(expiryUtc).HandleAsync(new GetActiveAlertsQuery());
        var afterExpiry = await CreateQueryHandler(expiryUtc.AddMinutes(5)).HandleAsync(new GetActiveAlertsQuery());

        Assert.That(atExpiry, Has.Count.EqualTo(1));
        Assert.That(atExpiry[0].IsSnoozed, Is.False);
        Assert.That(afterExpiry, Has.Count.EqualTo(1));
        Assert.That(afterExpiry[0].IsSnoozed, Is.False);
    }

    [Test]
    public async Task SnoozeAlertValidator_RejectsInvalidInput()
    {
        var handler = new SnoozeAlertHandler(new SnoozeAlertValidator(), _repository, new FakeClock(FixedUtcNow));

        var emptyKey = await handler.HandleAsync(new SnoozeAlertCommand
        {
            AlertKey = " ",
            Fingerprint = "LoanLtv:Warning",
            Hours = 24
        });
        var emptyFp = await handler.HandleAsync(new SnoozeAlertCommand
        {
            AlertKey = "LoanLtv:loan-1",
            Fingerprint = "",
            Hours = 24
        });
        var nonPositiveHours = await handler.HandleAsync(new SnoozeAlertCommand
        {
            AlertKey = "LoanLtv:loan-1",
            Fingerprint = "LoanLtv:Warning",
            Hours = 0
        });

        Assert.Multiple(() =>
        {
            Assert.That(emptyKey.IsFailure, Is.True);
            Assert.That(emptyKey.Error!.Code, Is.EqualTo("VALIDATION_FAILED"));
            Assert.That(emptyFp.IsFailure, Is.True);
            Assert.That(emptyFp.Error!.Code, Is.EqualTo("VALIDATION_FAILED"));
            Assert.That(nonPositiveHours.IsFailure, Is.True);
            Assert.That(nonPositiveHours.Error!.Code, Is.EqualTo("VALIDATION_FAILED"));
        });
    }

    [Test]
    public async Task DismissAlertCommand_SuppressesUntilFingerprintChanges()
    {
        var clock = new FakeClock(FixedUtcNow);
        var dismissHandler = new DismissAlertHandler(new DismissAlertValidator(), _repository, clock);

        var result = await dismissHandler.HandleAsync(new DismissAlertCommand
        {
            AlertKey = "LoanLtv:loan-1",
            Fingerprint = "LoanLtv:Warning"
        });

        Assert.That(result.IsSuccess, Is.True);

        var stored = await _queries.GetByKeyAsync("LoanLtv:loan-1");
        Assert.That(stored, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(stored!.IsDismissed, Is.True);
            Assert.That(stored.SnoozedUntilUtc, Is.Null);
        });

        // Same fingerprint remains suppressed
        _mockAssetQueries.GetAllAsync().Returns(new[] { CreateWarningLoan(health: LoanHealthStatus.Warning) });
        var suppressed = await CreateQueryHandler(FixedUtcNow.AddDays(30)).HandleAsync(new GetActiveAlertsQuery());
        Assert.That(suppressed, Is.Empty);

        // Escalation changes fingerprint -> resurfaces automatically
        _mockAssetQueries.GetAllAsync().Returns(new[] { CreateWarningLoan(health: LoanHealthStatus.Danger) });
        var resurfaced = await CreateQueryHandler(FixedUtcNow.AddDays(30)).HandleAsync(new GetActiveAlertsQuery());
        Assert.That(resurfaced, Has.Count.EqualTo(1));
        Assert.That(resurfaced[0].Fingerprint, Is.EqualTo("LoanLtv:Danger"));
        Assert.That(resurfaced[0].Severity, Is.EqualTo(AlertSeverity.Critical));
    }

    [Test]
    public async Task ResetDismissedAlertsCommand_ClearsDismissedButPreservesActiveSnoozes()
    {
        var clock = new FakeClock(FixedUtcNow);
        var dismissHandler = new DismissAlertHandler(new DismissAlertValidator(), _repository, clock);
        var snoozeHandler = new SnoozeAlertHandler(new SnoozeAlertValidator(), _repository, clock);
        var resetHandler = new ResetDismissedAlertsHandler(_repository);

        await dismissHandler.HandleAsync(new DismissAlertCommand
        {
            AlertKey = "LoanLtv:loan-dismissed",
            Fingerprint = "LoanLtv:Warning"
        });
        await snoozeHandler.HandleAsync(new SnoozeAlertCommand
        {
            AlertKey = "LoanLtv:loan-snoozed",
            Fingerprint = "LoanLtv:Warning",
            Hours = 24
        });

        var resetResult = await resetHandler.HandleAsync(new ResetDismissedAlertsCommand());
        Assert.That(resetResult.IsSuccess, Is.True);

        var dismissedRow = await _queries.GetByKeyAsync("LoanLtv:loan-dismissed");
        var snoozedRow = await _queries.GetByKeyAsync("LoanLtv:loan-snoozed");

        Assert.Multiple(() =>
        {
            Assert.That(dismissedRow, Is.Null);
            Assert.That(snoozedRow, Is.Not.Null);
            Assert.That(snoozedRow!.SnoozedUntilUtc, Is.EqualTo(FixedUtcNow.AddHours(24)));
        });
    }

    [Test]
    public async Task UpsertAsync_SameAlertKey_UpdatesExistingRowWithoutDuplicates()
    {
        var clock = new FakeClock(FixedUtcNow);
        var snoozeHandler = new SnoozeAlertHandler(new SnoozeAlertValidator(), _repository, clock);
        var dismissHandler = new DismissAlertHandler(new DismissAlertValidator(), _repository, clock);

        await snoozeHandler.HandleAsync(new SnoozeAlertCommand
        {
            AlertKey = "LoanLtv:loan-1",
            Fingerprint = "LoanLtv:Warning",
            Hours = 24
        });

        await dismissHandler.HandleAsync(new DismissAlertCommand
        {
            AlertKey = "LoanLtv:loan-1",
            Fingerprint = "LoanLtv:Warning"
        });

        var all = await _queries.GetAllAsync();
        Assert.That(all, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(all[0].IsDismissed, Is.True);
            Assert.That(all[0].SnoozedUntilUtc, Is.Null);
        });

        // Unique index enforces uniqueness at LiteDB level
        Assert.Throws<LiteException>(() =>
            _localDatabase.GetAlertAcknowledgements().Insert(new AlertAcknowledgementEntity
            {
                Id = ObjectId.NewObjectId(),
                AlertKey = "LoanLtv:loan-1",
                Fingerprint = "LoanLtv:Danger",
                IsDismissed = false,
                UpdatedAtUtc = FixedUtcNow
            }));
    }
}
