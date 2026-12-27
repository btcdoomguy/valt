using NSubstitute;
using Valt.App.Kernel.Notifications;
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
using Valt.Core.Modules.Goals;
using Valt.Infra.Modules.Alerts;
using Valt.Infra.Settings;
using Valt.Tests.Builders;

namespace Valt.Tests.Alerts;

[TestFixture]
public class AlertSettingsTests : DatabaseTest
{
    private INotificationPublisher _notificationPublisher = null!;
    private static readonly DateTime FixedUtcNow = new(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public new void SetUp()
    {
        _localDatabase.GetSettings().DeleteAll();
        _notificationPublisher = Substitute.For<INotificationPublisher>();
    }

    [Test]
    public void AlertSettings_Defaults_MatchExpectedValues()
    {
        var settings = new AlertSettings(_localDatabase, _notificationPublisher);

        Assert.Multiple(() =>
        {
            Assert.That(settings.EnableLoanAlerts, Is.True);
            Assert.That(settings.EnableLeverageAlerts, Is.True);
            Assert.That(settings.EnableLiquidityPoolAlerts, Is.True);
            Assert.That(settings.EnableFixedExpenseAlerts, Is.True);
            Assert.That(settings.EnableGoalAlerts, Is.True);
            Assert.That(settings.LoanRepaymentLeadDays, Is.EqualTo(7));
            Assert.That(settings.DecreasingGoalWarningPercent, Is.EqualTo(80));
        });
    }

    [Test]
    public void AlertSettings_SaveAndReload_PersistsTogglesAndThresholds()
    {
        var settings = new AlertSettings(_localDatabase, _notificationPublisher)
        {
            EnableLoanAlerts = false,
            EnableLeverageAlerts = true,
            EnableLiquidityPoolAlerts = false,
            EnableFixedExpenseAlerts = false,
            EnableGoalAlerts = true,
            LoanRepaymentLeadDays = 14,
            DecreasingGoalWarningPercent = 75
        };

        settings.Save();

        var reloaded = new AlertSettings(_localDatabase, _notificationPublisher);

        Assert.Multiple(() =>
        {
            Assert.That(reloaded.EnableLoanAlerts, Is.False);
            Assert.That(reloaded.EnableLeverageAlerts, Is.True);
            Assert.That(reloaded.EnableLiquidityPoolAlerts, Is.False);
            Assert.That(reloaded.EnableFixedExpenseAlerts, Is.False);
            Assert.That(reloaded.EnableGoalAlerts, Is.True);
            Assert.That(reloaded.LoanRepaymentLeadDays, Is.EqualTo(14));
            Assert.That(reloaded.DecreasingGoalWarningPercent, Is.EqualTo(75));
        });
    }

    [Test]
    public async Task GetActiveAlertsHandler_HonorsPersistedAlertSettingsTogglesAndThresholds()
    {
        var settings = new AlertSettings(_localDatabase, _notificationPublisher)
        {
            EnableLoanAlerts = true,
            EnableGoalAlerts = false,
            LoanRepaymentLeadDays = 14
        };
        settings.Save();

        var reloadedSettings = new AlertSettings(_localDatabase, _notificationPublisher);

        var clock = new FakeClock(FixedUtcNow);
        var today = clock.GetCurrentLocalDate();

        var assetQueries = Substitute.For<IAssetQueries>();
        var fixedExpenseQueries = Substitute.For<IFixedExpenseQueries>();
        var goalQueries = Substitute.For<IGoalQueries>();
        var ackQueries = new AlertAcknowledgementQueries(_localDatabase);

        assetQueries.GetAllAsync().Returns(new[]
        {
            new AssetDTO
            {
                Id = "loan-1",
                Name = "Ledn",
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
                LoanHealthStatusId = (int)LoanHealthStatus.Healthy,
                CurrentLtv = 40m,
                RepaymentDate = today.AddDays(10) // > default 7d, <= configured 14d
            }
        });
        fixedExpenseQueries.GetFixedExpensesOfMonthAsync(Arg.Any<DateOnly>())
            .Returns(Array.Empty<FixedExpenseEntryDTO>());
        goalQueries.GetGoalsAsync(Arg.Any<DateOnly?>()).Returns(new[]
        {
            new GoalDTO
            {
                Id = "goal-1",
                RefDate = today,
                Period = (int)GoalPeriods.Monthly,
                StartDate = null,
                Progress = 90m,
                IsUpToDate = true,
                LastUpdatedAt = FixedUtcNow,
                State = (int)GoalStates.Open,
                GoalType = new SpendingLimitGoalTypeOutputDTO
                {
                    TargetAmount = 1000m,
                    CalculatedSpending = 900m
                }
            }
        });

        var handler = new GetActiveAlertsHandler(
            assetQueries,
            fixedExpenseQueries,
            goalQueries,
            ackQueries,
            reloadedSettings,
            clock);

        var alerts = await handler.HandleAsync(new GetActiveAlertsQuery());

        Assert.That(alerts, Has.Count.EqualTo(1));
        Assert.That(alerts[0].AlertKey, Is.EqualTo("LoanRepayment:loan-1"));
    }
}
