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
using Valt.Core.Modules.Budget.FixedExpenses;
using Valt.Core.Modules.Goals;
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
            Assert.That(ltvAlert.Kind, Is.EqualTo(AlertKind.LoanLtvDanger));
            Assert.That(ltvAlert.SubjectName, Is.EqualTo("Ledn"));
            Assert.That(ltvAlert.MetricValue, Is.EqualTo(82.5m));
            Assert.That(ltvAlert.Title, Does.Contain("Ledn"));
            Assert.That(ltvAlert.Message, Does.Contain("82.5"));
            Assert.That(ltvAlert.SafeModeMessage, Does.Contain("Ledn"));
            Assert.That(ltvAlert.SafeModeMessage, Does.Not.Match(@"\d"));
        });

        var repaymentAlert = result.Single(a => a.AlertKey == "LoanRepayment:loan-1");
        Assert.Multiple(() =>
        {
            Assert.That(repaymentAlert.Severity, Is.EqualTo(AlertSeverity.Warning));
            Assert.That(repaymentAlert.Fingerprint, Is.EqualTo("LoanRepayment:DueSoon"));
            Assert.That(repaymentAlert.Kind, Is.EqualTo(AlertKind.LoanRepaymentDueSoon));
            Assert.That(repaymentAlert.SubjectName, Is.EqualTo("Ledn"));
            Assert.That(repaymentAlert.ReferenceDate, Is.EqualTo(today.AddDays(5)));
            Assert.That(repaymentAlert.DaysCount, Is.EqualTo(5));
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
        Assert.Multiple(() =>
        {
            Assert.That(result[0].Severity, Is.EqualTo(AlertSeverity.Warning));
            Assert.That(result[0].Fingerprint, Is.EqualTo("LoanLtv:Warning"));
            Assert.That(result[0].Kind, Is.EqualTo(AlertKind.LoanLtvWarning));
            Assert.That(result[0].SubjectName, Is.EqualTo("Unchained"));
            Assert.That(result[0].MetricValue, Is.EqualTo(68m));
        });
    }

    [Test]
    public async Task BtcLoan_RepaymentOverdue_SetsOverdueKindAndMetadata()
    {
        var today = _clock.GetCurrentLocalDate();
        var repaymentDate = today.AddDays(-3);
        var loan = CreateBtcLoanAsset("loan-3", "Strike", LoanStatus.Active, LoanHealthStatus.Healthy, 40m, repaymentDate);
        _assetQueries.GetAllAsync().Returns(new[] { loan });

        var result = await CreateHandler().HandleAsync(new GetActiveAlertsQuery());

        Assert.That(result, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(result[0].Kind, Is.EqualTo(AlertKind.LoanRepaymentOverdue));
            Assert.That(result[0].SubjectName, Is.EqualTo("Strike"));
            Assert.That(result[0].ReferenceDate, Is.EqualTo(repaymentDate));
            Assert.That(result[0].DaysCount, Is.EqualTo(0));
            Assert.That(result[0].Title, Is.EqualTo("Strike Repayment Overdue"));
        });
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

    [Test]
    public async Task LeveragedPosition_AtRisk_EmitsCriticalAndSafeModeOmitsNumbers()
    {
        var atRisk = new AssetDTO
        {
            Id = "lev-1",
            Name = "BTC 5x Long",
            AssetTypeId = (int)AssetTypes.LeveragedPosition,
            AssetTypeName = "Leveraged Position",
            Icon = "trending_up",
            IncludeInNetWorth = true,
            Visible = true,
            LastPriceUpdateAt = FixedUtcNow,
            CreatedAt = FixedUtcNow,
            DisplayOrder = 0,
            CurrentPrice = 0m,
            CurrentValue = 0m,
            CurrencyCode = "USD",
            IsAtRisk = true,
            DistanceToLiquidation = 4.2m
        };
        var safe = atRisk with { Id = "lev-2", Name = "BTC 2x Long", IsAtRisk = false };

        _assetQueries.GetAllAsync().Returns(new[] { atRisk, safe });

        var result = await CreateHandler().HandleAsync(new GetActiveAlertsQuery());

        Assert.That(result, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(result[0].AlertKey, Is.EqualTo("LeverageRisk:lev-1"));
            Assert.That(result[0].Fingerprint, Is.EqualTo("LeverageRisk:AtRisk"));
            Assert.That(result[0].Category, Is.EqualTo(AlertCategory.LeveragedPosition));
            Assert.That(result[0].Severity, Is.EqualTo(AlertSeverity.Critical));
            Assert.That(result[0].TargetTab, Is.EqualTo("Assets"));
            Assert.That(result[0].TargetEntityId, Is.EqualTo("lev-1"));
            Assert.That(result[0].Kind, Is.EqualTo(AlertKind.LeveragedPositionAtRisk));
            Assert.That(result[0].SubjectName, Is.EqualTo("BTC 5x Long"));
            Assert.That(result[0].MetricValue, Is.EqualTo(4.2m));
            Assert.That(result[0].SafeModeMessage, Does.Contain("BTC 5x Long"));
            Assert.That(result[0].SafeModeMessage, Does.Not.Contain("4.2"));
        });
    }

    [Test]
    public async Task LiquidityPool_BelowAndAboveRange_EmitWarning_InRangeAndClosedIgnored()
    {
        AssetDTO MakeLp(string id, string name, LiquidityPoolRangeStatus status) => new()
        {
            Id = id,
            Name = name,
            AssetTypeId = (int)AssetTypes.LiquidityPool,
            AssetTypeName = "Liquidity Pool",
            Icon = "pool",
            IncludeInNetWorth = true,
            Visible = true,
            LastPriceUpdateAt = FixedUtcNow,
            CreatedAt = FixedUtcNow,
            DisplayOrder = 0,
            CurrentPrice = 0m,
            CurrentValue = 0m,
            CurrencyCode = "USD",
            RangeStatusId = (int)status
        };

        _assetQueries.GetAllAsync().Returns(new[]
        {
            MakeLp("lp-1", "WBTC/USDC", LiquidityPoolRangeStatus.BelowRange),
            MakeLp("lp-2", "ETH/USDC", LiquidityPoolRangeStatus.AboveRange),
            MakeLp("lp-3", "SOL/USDC", LiquidityPoolRangeStatus.InRange),
            MakeLp("lp-4", "OLD/USDC", LiquidityPoolRangeStatus.Closed)
        });

        var result = await CreateHandler().HandleAsync(new GetActiveAlertsQuery());

        Assert.That(result, Has.Count.EqualTo(2));
        Assert.Multiple(() =>
        {
            var below = result.Single(a => a.AlertKey == "LiquidityPoolRange:lp-1");
            Assert.That(below.Severity, Is.EqualTo(AlertSeverity.Warning));
            Assert.That(below.Fingerprint, Is.EqualTo("LiquidityPool:BelowRange"));
            Assert.That(below.Kind, Is.EqualTo(AlertKind.LiquidityPoolBelowRange));
            Assert.That(below.SubjectName, Is.EqualTo("WBTC/USDC"));
            Assert.That(below.SafeModeMessage, Does.Contain("WBTC/USDC"));

            var above = result.Single(a => a.AlertKey == "LiquidityPoolRange:lp-2");
            Assert.That(above.Severity, Is.EqualTo(AlertSeverity.Warning));
            Assert.That(above.Fingerprint, Is.EqualTo("LiquidityPool:AboveRange"));
            Assert.That(above.Kind, Is.EqualTo(AlertKind.LiquidityPoolAboveRange));
            Assert.That(above.SubjectName, Is.EqualTo("ETH/USDC"));
            Assert.That(above.SafeModeMessage, Does.Contain("ETH/USDC"));
        });
    }

    [Test]
    public async Task FixedExpense_OverdueAndDueToday_EmitCorrectSeverities_FutureAndPaidIgnored()
    {
        var today = _clock.GetCurrentLocalDate();
        _fixedExpenseQueries.GetFixedExpensesOfMonthAsync(today).Returns(new[]
        {
            new FixedExpenseEntryDTO("fe-1", "Rent", null, today.AddDays(-2), null, 1500m, null, null, "USD", FixedExpenseRecordState.Empty, null),
            new FixedExpenseEntryDTO("fe-2", "Internet", null, today, null, 80m, null, null, "USD", FixedExpenseRecordState.Empty, null),
            new FixedExpenseEntryDTO("fe-3", "Power", null, today.AddDays(3), null, 100m, null, null, "USD", FixedExpenseRecordState.Empty, null),
            new FixedExpenseEntryDTO("fe-4", "Water", null, today.AddDays(-1), null, 40m, null, null, "USD", FixedExpenseRecordState.Paid, "tx-1")
        });

        var result = await CreateHandler().HandleAsync(new GetActiveAlertsQuery());

        Assert.That(result, Has.Count.EqualTo(2));
        var overdue = result.Single(a => a.AlertKey == $"FixedExpense:fe-1:{today:yyyy-MM}");
        var dueToday = result.Single(a => a.AlertKey == $"FixedExpense:fe-2:{today:yyyy-MM}");
        Assert.Multiple(() =>
        {
            Assert.That(overdue.Severity, Is.EqualTo(AlertSeverity.Warning));
            Assert.That(overdue.Fingerprint, Is.EqualTo("Expense:Overdue"));
            Assert.That(overdue.TargetTab, Is.EqualTo("Transactions"));
            Assert.That(overdue.Kind, Is.EqualTo(AlertKind.FixedExpenseOverdue));
            Assert.That(overdue.SubjectName, Is.EqualTo("Rent"));
            Assert.That(overdue.ReferenceDate, Is.EqualTo(today.AddDays(-2)));
            Assert.That(overdue.SafeModeMessage, Does.Contain("Rent"));
            Assert.That(overdue.SafeModeMessage, Does.Not.Match(@"\d"));

            Assert.That(dueToday.Severity, Is.EqualTo(AlertSeverity.Info));
            Assert.That(dueToday.Fingerprint, Is.EqualTo("Expense:DueToday"));
            Assert.That(dueToday.Kind, Is.EqualTo(AlertKind.FixedExpenseDueToday));
            Assert.That(dueToday.SubjectName, Is.EqualTo("Internet"));
            Assert.That(dueToday.ReferenceDate, Is.EqualTo(today));
            Assert.That(dueToday.MetricValue, Is.EqualTo(80m));
            Assert.That(dueToday.CurrencyCode, Is.EqualTo("USD"));
            Assert.That(dueToday.SafeModeMessage, Does.Contain("Internet"));
            Assert.That(dueToday.SafeModeMessage, Does.Not.Match(@"\d"));
        });
    }

    [Test]
    public async Task DecreasingGoal_FailedAndThresholdBoundary_EvaluatedCorrectly()
    {
        var today = _clock.GetCurrentLocalDate();
        GoalDTO MakeGoal(string id, GoalStates state, decimal progress, GoalTypeOutputDTO type) => new()
        {
            Id = id,
            RefDate = today,
            Period = (int)GoalPeriods.Monthly,
            StartDate = null,
            Progress = progress,
            IsUpToDate = true,
            LastUpdatedAt = FixedUtcNow,
            State = (int)state,
            GoalType = type
        };

        _goalQueries.GetGoalsAsync(today).Returns(new[]
        {
            MakeGoal("g-failed", GoalStates.Failed, 110m, new SpendingLimitGoalTypeOutputDTO { TargetAmount = 1000m, CalculatedSpending = 1100m }),
            MakeGoal("g-at-threshold", GoalStates.Open, 80m, new ReduceExpenseCategoryGoalTypeOutputDTO { CategoryId = "c-1", CategoryName = "Dining", TargetAmount = 500m, CalculatedSpending = 400m }),
            MakeGoal("g-below-threshold", GoalStates.Open, 79.99m, new SpendingLimitGoalTypeOutputDTO { TargetAmount = 1000m, CalculatedSpending = 799.9m }),
            MakeGoal("g-zero-to-success", GoalStates.Open, 95m, new StackBitcoinGoalTypeOutputDTO { TargetSats = 100000, CalculatedSats = 95000 })
        });

        var result = await CreateHandler().HandleAsync(new GetActiveAlertsQuery());

        Assert.That(result, Has.Count.EqualTo(2));
        var failed = result.Single(a => a.AlertKey == "Goal:g-failed");
        var threshold = result.Single(a => a.AlertKey == "Goal:g-at-threshold");
        Assert.Multiple(() =>
        {
            Assert.That(failed.Severity, Is.EqualTo(AlertSeverity.Warning));
            Assert.That(failed.Fingerprint, Is.EqualTo("Goal:Failed"));
            Assert.That(failed.TargetTab, Is.EqualTo("Transactions"));
            Assert.That(failed.Kind, Is.EqualTo(AlertKind.DecreasingGoalFailed));
            Assert.That(failed.GoalKind, Is.EqualTo(AlertGoalKind.SpendingLimit));
            Assert.That(failed.SubjectName, Is.Null);
            Assert.That(failed.MetricValue, Is.EqualTo(110m));
            Assert.That(failed.SafeModeMessage, Does.Not.Match(@"\d"));

            Assert.That(threshold.Severity, Is.EqualTo(AlertSeverity.Info));
            Assert.That(threshold.Fingerprint, Is.EqualTo("Goal:OpenThreshold"));
            Assert.That(threshold.Kind, Is.EqualTo(AlertKind.DecreasingGoalApproachingLimit));
            Assert.That(threshold.GoalKind, Is.EqualTo(AlertGoalKind.ReduceExpenseCategory));
            Assert.That(threshold.SubjectName, Is.EqualTo("Dining"));
            Assert.That(threshold.MetricValue, Is.EqualTo(80m));
            Assert.That(threshold.SafeModeMessage, Does.Contain("Dining"));
            Assert.That(threshold.SafeModeMessage, Does.Not.Match(@"\d"));
        });
    }

    [Test]
    public async Task TogglesDisabled_SkipsDisabledCategories()
    {
        var today = _clock.GetCurrentLocalDate();
        _settings.EnableLoanAlerts.Returns(false);
        _settings.EnableLeverageAlerts.Returns(false);
        _settings.EnableLiquidityPoolAlerts.Returns(false);
        _settings.EnableFixedExpenseAlerts.Returns(false);
        _settings.EnableGoalAlerts.Returns(false);

        _assetQueries.GetAllAsync().Returns(new[]
        {
            CreateBtcLoanAsset("loan-1", "Ledn", LoanStatus.Active, LoanHealthStatus.Danger, 85m, today.AddDays(1))
        });

        var result = await CreateHandler().HandleAsync(new GetActiveAlertsQuery());

        Assert.That(result, Is.Empty);
        await _assetQueries.DidNotReceive().GetAllAsync();
        await _fixedExpenseQueries.DidNotReceive().GetFixedExpensesOfMonthAsync(Arg.Any<DateOnly>());
        await _goalQueries.DidNotReceive().GetGoalsAsync(Arg.Any<DateOnly?>());
    }

    [Test]
    public async Task Ordering_SeverityDescendingThenCategoryAscending()
    {
        var today = _clock.GetCurrentLocalDate();
        _assetQueries.GetAllAsync().Returns(new[]
        {
            CreateBtcLoanAsset("loan-warn", "Ledn", LoanStatus.Active, LoanHealthStatus.Warning),
            new AssetDTO
            {
                Id = "lev-1",
                Name = "BTC 5x",
                AssetTypeId = (int)AssetTypes.LeveragedPosition,
                AssetTypeName = "Leveraged Position",
                Icon = "trending_up",
                IncludeInNetWorth = true,
                Visible = true,
                LastPriceUpdateAt = FixedUtcNow,
                CreatedAt = FixedUtcNow,
                DisplayOrder = 0,
                CurrentPrice = 0m,
                CurrentValue = 0m,
                CurrencyCode = "USD",
                IsAtRisk = true
            }
        });
        _fixedExpenseQueries.GetFixedExpensesOfMonthAsync(today).Returns(new[]
        {
            new FixedExpenseEntryDTO("fe-1", "Rent", null, today.AddDays(-1), null, 100m, null, null, "USD", FixedExpenseRecordState.Empty, null),
            new FixedExpenseEntryDTO("fe-2", "Internet", null, today, null, 50m, null, null, "USD", FixedExpenseRecordState.Empty, null)
        });

        var result = await CreateHandler().HandleAsync(new GetActiveAlertsQuery());

        Assert.That(result.Select(a => a.AlertKey).ToArray(), Is.EqualTo(new[]
        {
            "LeverageRisk:lev-1",
            "LoanLtv:loan-warn",
            $"FixedExpense:fe-1:{today:yyyy-MM}",
            $"FixedExpense:fe-2:{today:yyyy-MM}"
        }));
    }
}
