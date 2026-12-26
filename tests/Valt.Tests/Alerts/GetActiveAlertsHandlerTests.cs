using NSubstitute;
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
using Valt.Tests.Builders;

namespace Valt.Tests.Alerts;

[TestFixture]
public class GetActiveAlertsHandlerTests
{
    private IAssetQueries _assetQueries = null!;
    private IFixedExpenseQueries _fixedExpenseQueries = null!;
    private IGoalQueries _goalQueries = null!;
    private IAlertAcknowledgementQueries _acknowledgementQueries = null!;
    private IAlertSettings _settings = null!;
    private FakeClock _clock = null!;

    private static readonly DateTime FixedUtcNow = new(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public void SetUp()
    {
        _assetQueries = Substitute.For<IAssetQueries>();
        _fixedExpenseQueries = Substitute.For<IFixedExpenseQueries>();
        _goalQueries = Substitute.For<IGoalQueries>();
        _acknowledgementQueries = Substitute.For<IAlertAcknowledgementQueries>();
        _settings = Substitute.For<IAlertSettings>();
        _clock = new FakeClock(FixedUtcNow);

        _assetQueries.GetAllAsync().Returns(Array.Empty<AssetDTO>());
        _fixedExpenseQueries.GetFixedExpensesOfMonthAsync(Arg.Any<DateOnly>())
            .Returns(Array.Empty<FixedExpenseEntryDTO>());
        _goalQueries.GetGoalsAsync(Arg.Any<DateOnly?>())
            .Returns(Array.Empty<GoalDTO>());
        _acknowledgementQueries.GetAllAsync()
            .Returns(Array.Empty<AlertAcknowledgementDTO>());

        _settings.EnableLoanAlerts.Returns(true);
        _settings.EnableLeverageAlerts.Returns(true);
        _settings.EnableLiquidityPoolAlerts.Returns(true);
        _settings.EnableFixedExpenseAlerts.Returns(true);
        _settings.EnableGoalAlerts.Returns(true);
        _settings.LoanRepaymentLeadDays.Returns(7);
        _settings.DecreasingGoalWarningPercent.Returns(80);
    }

    private GetActiveAlertsHandler CreateHandler() =>
        new(_assetQueries, _fixedExpenseQueries, _goalQueries, _acknowledgementQueries, _settings, _clock);

    private static AssetDTO CreateBtcLoanAsset(
        string id,
        string name,
        LoanStatus status = LoanStatus.Active,
        LoanHealthStatus health = LoanHealthStatus.Healthy,
        decimal? currentLtv = 50m,
        DateOnly? repaymentDate = null) => new()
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
        LoanStatusId = (int)status,
        LoanHealthStatusId = (int)health,
        CurrentLtv = currentLtv,
        RepaymentDate = repaymentDate
    };

    [Test]
    public async Task BtcLoan_DangerAndRepaymentSoon_EmitsTwoIndependentAlerts()
    {
        var today = _clock.GetCurrentLocalDate();
        var loan = CreateBtcLoanAsset(
            "loan-1",
            "Ledn",
            LoanStatus.Active,
            LoanHealthStatus.Danger,
            currentLtv: 82.5m,
            repaymentDate: today.AddDays(5));

        _assetQueries.GetAllAsync().Returns(new[] { loan });

        var result = await CreateHandler().HandleAsync(new GetActiveAlertsQuery());

        Assert.That(result, Has.Count.EqualTo(2));

        var ltvAlert = result.Single(a => a.AlertKey == "LoanLtv:loan-1");
        Assert.Multiple(() =>
        {
            Assert.That(ltvAlert.Severity, Is.EqualTo(AlertSeverity.Critical));
            Assert.That(ltvAlert.Fingerprint, Is.EqualTo("LoanLtv:Danger"));
            Assert.That(ltvAlert.TargetTab, Is.EqualTo("Assets"));
            Assert.That(ltvAlert.TargetEntityId, Is.EqualTo("loan-1"));
            Assert.That(ltvAlert.SafeModeMessage, Does.Contain("Ledn"));
            Assert.That(ltvAlert.SafeModeMessage, Does.Not.Match(@"\d"));
        });

        var repaymentAlert = result.Single(a => a.AlertKey == "LoanRepayment:loan-1");
        Assert.Multiple(() =>
        {
            Assert.That(repaymentAlert.Severity, Is.EqualTo(AlertSeverity.Warning));
            Assert.That(repaymentAlert.Fingerprint, Is.EqualTo("LoanRepayment:DueSoon"));
            Assert.That(repaymentAlert.SafeModeMessage, Does.Contain("Ledn"));
            Assert.That(repaymentAlert.SafeModeMessage, Does.Not.Match(@"\d"));
        });
    }

    [Test]
    public async Task BtcLoan_WarningLtv_EmitsWarningAlert()
    {
        var loan = CreateBtcLoanAsset("loan-2", "Unchained", LoanStatus.Active, LoanHealthStatus.Warning, 68m);
        _assetQueries.GetAllAsync().Returns(new[] { loan });

        var result = await CreateHandler().HandleAsync(new GetActiveAlertsQuery());

        Assert.That(result, Has.Count.EqualTo(1));
        Assert.That(result[0].Severity, Is.EqualTo(AlertSeverity.Warning));
        Assert.That(result[0].Fingerprint, Is.EqualTo("LoanLtv:Warning"));
    }

    [Test]
    public async Task BtcLoan_RepaidLoan_IsIgnored()
    {
        var today = _clock.GetCurrentLocalDate();
        var loan = CreateBtcLoanAsset(
            "loan-repaid",
            "OldLoan",
            LoanStatus.Repaid,
            LoanHealthStatus.Danger,
            repaymentDate: today.AddDays(1));
        _assetQueries.GetAllAsync().Returns(new[] { loan });

        var result = await CreateHandler().HandleAsync(new GetActiveAlertsQuery());

        Assert.That(result, Is.Empty);
    }

    [Test]
    public async Task Acknowledgement_FingerprintEscalation_ResurfacesAlert()
    {
        var loan = CreateBtcLoanAsset("loan-1", "Ledn", LoanStatus.Active, LoanHealthStatus.Danger, 85m);
        _assetQueries.GetAllAsync().Returns(new[] { loan });
        _acknowledgementQueries.GetAllAsync().Returns(new[]
        {
            new AlertAcknowledgementDTO
            {
                AlertKey = "LoanLtv:loan-1",
                Fingerprint = "LoanLtv:Warning",
                IsDismissed = true,
                UpdatedAtUtc = FixedUtcNow.AddDays(-1)
            }
        });

        var result = await CreateHandler().HandleAsync(new GetActiveAlertsQuery());

        Assert.That(result, Has.Count.EqualTo(1));
        Assert.That(result[0].Fingerprint, Is.EqualTo("LoanLtv:Danger"));
        Assert.That(result[0].IsDismissed, Is.False);
    }

    [Test]
    public async Task Acknowledgement_SnoozeExpiryBoundary_SuppressesFutureAndShowsExpired()
    {
        var loan1 = CreateBtcLoanAsset("loan-snoozed", "Ledn", LoanStatus.Active, LoanHealthStatus.Warning);
        var loan2 = CreateBtcLoanAsset("loan-expired", "Salt", LoanStatus.Active, LoanHealthStatus.Warning);
        _assetQueries.GetAllAsync().Returns(new[] { loan1, loan2 });
        _acknowledgementQueries.GetAllAsync().Returns(new[]
        {
            new AlertAcknowledgementDTO
            {
                AlertKey = "LoanLtv:loan-snoozed",
                Fingerprint = "LoanLtv:Warning",
                SnoozedUntilUtc = FixedUtcNow.AddMinutes(1),
                IsDismissed = false,
                UpdatedAtUtc = FixedUtcNow
            },
            new AlertAcknowledgementDTO
            {
                AlertKey = "LoanLtv:loan-expired",
                Fingerprint = "LoanLtv:Warning",
                SnoozedUntilUtc = FixedUtcNow,
                IsDismissed = false,
                UpdatedAtUtc = FixedUtcNow.AddHours(-1)
            }
        });

        var defaultResult = await CreateHandler().HandleAsync(new GetActiveAlertsQuery());
        Assert.That(defaultResult.Select(a => a.AlertKey), Is.EqualTo(new[] { "LoanLtv:loan-expired" }));

        var withSnoozed = await CreateHandler().HandleAsync(new GetActiveAlertsQuery(IncludeSnoozed: true));
        Assert.That(withSnoozed, Has.Count.EqualTo(2));
        Assert.That(withSnoozed.Single(a => a.AlertKey == "LoanLtv:loan-snoozed").IsSnoozed, Is.True);
    }

    [Test]
    public async Task Acknowledgement_Dismissed_HiddenByDefaultAndShownWhenIncludeDismissed()
    {
        var loan = CreateBtcLoanAsset("loan-1", "Ledn", LoanStatus.Active, LoanHealthStatus.Warning);
        _assetQueries.GetAllAsync().Returns(new[] { loan });
        _acknowledgementQueries.GetAllAsync().Returns(new[]
        {
            new AlertAcknowledgementDTO
            {
                AlertKey = "LoanLtv:loan-1",
                Fingerprint = "LoanLtv:Warning",
                IsDismissed = true,
                UpdatedAtUtc = FixedUtcNow
            }
        });

        var hidden = await CreateHandler().HandleAsync(new GetActiveAlertsQuery());
        Assert.That(hidden, Is.Empty);

        var shown = await CreateHandler().HandleAsync(new GetActiveAlertsQuery(IncludeDismissed: true));
        Assert.That(shown, Has.Count.EqualTo(1));
        Assert.That(shown[0].IsDismissed, Is.True);
    }
}
