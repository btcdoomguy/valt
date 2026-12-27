using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Notifications;
using Valt.App.Kernel.Queries;
using Valt.App.Modules.Alerts.DTOs;
using Valt.App.Modules.Assets.DTOs;
using Valt.App.Modules.Assets.Queries.GetAssetGroups;
using Valt.App.Modules.Assets.Queries.GetAssets;
using Valt.App.Modules.Assets.Queries.GetAssetSummary;
using Valt.App.Modules.Budget.FixedExpenses.Queries.GetFixedExpensesOfMonth;
using Valt.App.Modules.Goals.Contracts;
using Valt.App.Modules.Goals.DTOs;
using Valt.App.Modules.Goals.Queries.GetGoals;
using Valt.Core.Kernel.Abstractions.Time;
using Valt.Infra.DataAccess;
using Valt.Infra.Kernel;
using Valt.Infra.Kernel.BackgroundJobs;
using Valt.Infra.Settings;
using Valt.UI.Base;
using Valt.UI.Services;
using Valt.UI.State;
using Valt.UI.Views.Main;
using Valt.UI.Views.Main.Tabs.Assets;
using Valt.UI.Views.Main.Tabs.Transactions;

namespace Valt.Tests.UI.Screens;

[TestFixture]
public class AlertDeepLinkTests
{
    private IQueryDispatcher _queryDispatcher = null!;
    private ICommandDispatcher _commandDispatcher = null!;
    private ILocalDatabase _localDb = null!;
    private CurrencySettings _currencySettings = null!;
    private SecureModeState _secureModeState = null!;
    private IModalFactory _modalFactory = null!;
    private FilterState _filterState = null!;
    private IClock _clock = null!;
    private RatesState _ratesState = null!;

    [SetUp]
    public void SetUp()
    {
        WeakReferenceMessenger.Default.Reset();
        _queryDispatcher = Substitute.For<IQueryDispatcher>();
        _commandDispatcher = Substitute.For<ICommandDispatcher>();
        _localDb = Substitute.For<ILocalDatabase>();
        _localDb.HasDatabaseOpen.Returns(false);
        var notificationPublisher = Substitute.For<INotificationPublisher>();
        _currencySettings = new CurrencySettings(_localDb, notificationPublisher);
        _secureModeState = new SecureModeState();
        _modalFactory = Substitute.For<IModalFactory>();
        _filterState = new FilterState { MainDate = DateTime.Today };
        _clock = Substitute.For<IClock>();
        _clock.GetCurrentLocalDate().Returns(DateOnly.FromDateTime(DateTime.Today));
        _ratesState = new RatesState();
    }

    [TearDown]
    public void TearDown()
    {
        _ratesState.Dispose();
        _localDb.Dispose();
        WeakReferenceMessenger.Default.Reset();
    }

    [Test]
    public async Task AssetsViewModel_DeepLink_SelectsTargetAssetAndClearsPreviousSelection()
    {
        var asset1 = new AssetDTO
        {
            Id = "asset-1",
            Name = "Asset 1",
            AssetTypeId = 0,
            AssetTypeName = "Stock",
            Icon = "\xE8F5",
            IncludeInNetWorth = true,
            Visible = true,
            LastPriceUpdateAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow,
            DisplayOrder = 1,
            CurrencyCode = "USD",
            CurrentPrice = 1000m,
            CurrentValue = 1000m
        };
        var asset2 = new AssetDTO
        {
            Id = "asset-2",
            Name = "BTC Loan",
            AssetTypeId = 6,
            AssetTypeName = "BTC Loan",
            Icon = "\xE8F5",
            IncludeInNetWorth = true,
            Visible = true,
            LastPriceUpdateAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow,
            DisplayOrder = 2,
            CurrencyCode = "USD",
            CurrentPrice = 5000m,
            CurrentValue = 5000m
        };

        _queryDispatcher.DispatchAsync(Arg.Any<GetAssetsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<AssetDTO>>(new[] { asset1, asset2 }));
        _queryDispatcher.DispatchAsync(Arg.Any<GetAssetGroupsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<AssetGroupDTO>>(Array.Empty<AssetGroupDTO>()));
        _queryDispatcher.DispatchAsync(Arg.Any<GetAssetSummaryQuery>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new AssetSummaryDTO
            {
                TotalAssets = 2,
                VisibleAssets = 2,
                AssetsIncludedInNetWorth = 2,
                ValuesByCurrency = new List<AssetValueByCurrencyDTO>(),
                TotalAssetsValueInMainCurrency = 6000m,
                TotalLiabilitiesInMainCurrency = 0m,
                LiabilitiesCount = 0,
                TotalValueInMainCurrency = 6000m,
                TotalValueInSats = 6000000
            }));

        using var vm = new AssetsViewModel(
            _queryDispatcher,
            _commandDispatcher,
            _currencySettings,
            _ratesState,
            _secureModeState,
            _modalFactory,
            new BackgroundJobManager(Array.Empty<IBackgroundJob>()),
            Substitute.For<IFireAndForgetTaskRunner>(),
            Substitute.For<ILogger<AssetsViewModel>>());

        await vm.RefreshAsync();

        var first = vm.Assets.First(a => a.Id == "asset-1");
        first.IsSelected = true;
        vm.SelectedAsset = first;

        string? scrolledId = null;
        vm.ScrollToAssetRequested += (_, id) => scrolledId = id;

        WeakReferenceMessenger.Default.Send(new NavigateToAlertTargetMessage(AlertCategory.BtcLoan, "asset-2"));

        Assert.That(first.IsSelected, Is.False);
        Assert.That(vm.SelectedAsset, Is.Not.Null);
        Assert.That(vm.SelectedAsset!.Id, Is.EqualTo("asset-2"));
        Assert.That(vm.SelectedAsset.IsSelected, Is.True);
        Assert.That(scrolledId, Is.EqualTo("asset-2"));
    }

    [Test]
    public async Task FixedExpensesPanelViewModel_DeepLink_ResetsMonthFilterWhenAbsentAndSelectsTarget()
    {
        var currentMonth = DateOnly.FromDateTime(DateTime.Today);
        var prevMonthDate = DateTime.Today.AddMonths(-2);
        _filterState.MainDate = new DateTime(prevMonthDate.Year, prevMonthDate.Month, 1);

        var targetEntry = new FixedExpenseEntryDTO(
            "fe-99",
            "Rent",
            "cat-1",
            currentMonth,
            null,
            1500m,
            null,
            null,
            "USD");

        _queryDispatcher.DispatchAsync(Arg.Any<GetFixedExpensesOfMonthQuery>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var q = callInfo.Arg<GetFixedExpensesOfMonthQuery>();
                if (q.MonthYear.Year == currentMonth.Year && q.MonthYear.Month == currentMonth.Month)
                    return Task.FromResult<IReadOnlyList<FixedExpenseEntryDTO>>(new[] { targetEntry });
                return Task.FromResult<IReadOnlyList<FixedExpenseEntryDTO>>(Array.Empty<FixedExpenseEntryDTO>());
            });

        using var vm = new FixedExpensesPanelViewModel(
            _modalFactory,
            _queryDispatcher,
            _commandDispatcher,
            _ratesState,
            _currencySettings,
            _filterState,
            _clock,
            Substitute.For<ILogger<FixedExpensesPanelViewModel>>(),
            _secureModeState);

        await Task.Delay(50);
        Assert.That(vm.FixedExpenseEntries, Is.Empty);

        WeakReferenceMessenger.Default.Send(new NavigateToAlertTargetMessage(AlertCategory.FixedExpense, "fe-99"));
        await Task.Delay(100);

        Assert.That(_filterState.MainDate.Year, Is.EqualTo(currentMonth.Year));
        Assert.That(_filterState.MainDate.Month, Is.EqualTo(currentMonth.Month));
        Assert.That(vm.SelectedFixedExpense, Is.Not.Null);
        Assert.That(vm.SelectedFixedExpense!.Id, Is.EqualTo("fe-99"));
    }

    [Test]
    public async Task GoalsPanelViewModel_DeepLink_ResetsMonthFilterWhenAbsentAndSelectsTarget()
    {
        var currentMonth = DateOnly.FromDateTime(DateTime.Today);
        var prevMonthDate = DateTime.Today.AddMonths(-2);
        _filterState.MainDate = new DateTime(prevMonthDate.Year, prevMonthDate.Month, 1);

        var targetGoal = new GoalDTO
        {
            Id = "goal-77",
            RefDate = currentMonth,
            Period = 0,
            StartDate = null,
            Progress = 85m,
            IsUpToDate = true,
            LastUpdatedAt = DateTime.UtcNow,
            State = 0,
            GoalType = new SpendingLimitGoalTypeOutputDTO
            {
                TargetAmount = 1000m,
                CalculatedSpending = 850m
            }
        };

        _queryDispatcher.DispatchAsync(Arg.Any<GetGoalsQuery>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var q = callInfo.Arg<GetGoalsQuery>();
                if (q.FilterDate?.Year == currentMonth.Year && q.FilterDate?.Month == currentMonth.Month)
                    return Task.FromResult<IReadOnlyList<GoalDTO>>(new[] { targetGoal });
                return Task.FromResult<IReadOnlyList<GoalDTO>>(Array.Empty<GoalDTO>());
            });

        using var vm = new GoalsPanelViewModel(
            _commandDispatcher,
            _queryDispatcher,
            _modalFactory,
            Substitute.For<IGoalProgressState>(),
            _currencySettings,
            _filterState,
            Substitute.For<ILogger<GoalsPanelViewModel>>(),
            _secureModeState);

        await Task.Delay(50);
        Assert.That(vm.GoalEntries, Is.Empty);

        WeakReferenceMessenger.Default.Send(new NavigateToAlertTargetMessage(AlertCategory.DecreasingGoal, "goal-77"));
        await Task.Delay(100);

        Assert.That(_filterState.MainDate.Year, Is.EqualTo(currentMonth.Year));
        Assert.That(_filterState.MainDate.Month, Is.EqualTo(currentMonth.Month));
        Assert.That(vm.SelectedGoal, Is.Not.Null);
        Assert.That(vm.SelectedGoal!.Id, Is.EqualTo("goal-77"));
    }
}
