using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Valt.App.Kernel.Notifications;
using Valt.Infra.DataAccess;
using Valt.Infra.Modules.Configuration;
using Valt.Infra.Settings;
using Valt.Infra.TransactionTerms;
using Valt.UI.Base;
using Valt.UI.Services;
using Valt.UI.Services.FontScaling;
using Valt.UI.Services.LocalStorage;
using Valt.UI.Services.Theming;
using Valt.UI.Views.Main.Modals.Settings;

namespace Valt.Tests.UI.Screens;

[TestFixture]
public class SettingsViewModelAlertsTests
{
    [SetUp]
    public void SetUp()
    {
        WeakReferenceMessenger.Default.Reset();
    }

    [TearDown]
    public void TearDown()
    {
        WeakReferenceMessenger.Default.Reset();
    }

    [Test]
    public async Task SettingsViewModel_LoadsClampsAndSavesAlertSettings()
    {
        var localDb = Substitute.For<ILocalDatabase>();
        localDb.HasDatabaseOpen.Returns(false);
        var publisher = Substitute.For<INotificationPublisher>();

        var currencySettings = new CurrencySettings(localDb, publisher);
        var displaySettings = new DisplaySettings(localDb, publisher);
        var alertSettings = new AlertSettings(localDb, publisher)
        {
            EnableLoanAlerts = false,
            EnableLeverageAlerts = true,
            EnableLiquidityPoolAlerts = false,
            EnableFixedExpenseAlerts = true,
            EnableGoalAlerts = false,
            LoanRepaymentLeadDays = 14,
            DecreasingGoalWarningPercent = 75
        };

        var themeService = Substitute.For<IThemeService>();
        themeService.AvailableThemes.Returns(new[] { new ThemeDefinition("Dark", "Dark", "Dark", null!) });
        themeService.CurrentTheme.Returns("Dark");

        var fontScaleService = Substitute.For<IFontScaleService>();
        fontScaleService.CurrentScale.Returns(FontScale.Medium);

        var localStorage = Substitute.For<ILocalStorageService>();
        localStorage.LoadCulture().Returns("en-US");

        var configManager = Substitute.For<IConfigurationManager>();
        configManager.GetAvailableFiatCurrencies().Returns(new List<string> { "USD" });
        configManager.GetCurrenciesInUse().Returns(new List<string> { "USD" });

        var vm = new SettingsViewModel(
            currencySettings,
            displaySettings,
            localDb,
            Substitute.For<ITransactionTermService>(),
            Substitute.For<IModalFactory>(),
            localStorage,
            configManager,
            themeService,
            fontScaleService,
            Substitute.For<IFireAndForgetTaskRunner>(),
            Substitute.For<ILogger<SettingsViewModel>>(),
            alertSettings);

        Assert.That(vm.EnableLoanAlerts, Is.False);
        Assert.That(vm.EnableLeverageAlerts, Is.True);
        Assert.That(vm.EnableLiquidityPoolAlerts, Is.False);
        Assert.That(vm.EnableFixedExpenseAlerts, Is.True);
        Assert.That(vm.EnableGoalAlerts, Is.False);
        Assert.That(vm.LoanRepaymentLeadDays, Is.EqualTo(14));
        Assert.That(vm.DecreasingGoalWarningPercent, Is.EqualTo(75));

        vm.EnableLoanAlerts = true;
        vm.EnableGoalAlerts = true;
        vm.LoanRepaymentLeadDays = 200; // Should clamp to 90
        vm.DecreasingGoalWarningPercent = 0; // Should clamp to 1

        SettingsViewModel.Response? dialogResponse = null;
        vm.CloseDialog = r => dialogResponse = r as SettingsViewModel.Response;

        await vm.OkCommand.ExecuteAsync(null);

        Assert.That(dialogResponse, Is.Not.Null);
        Assert.That(dialogResponse!.Ok, Is.True);
        Assert.That(alertSettings.EnableLoanAlerts, Is.True);
        Assert.That(alertSettings.EnableGoalAlerts, Is.True);
        Assert.That(alertSettings.LoanRepaymentLeadDays, Is.EqualTo(90));
        Assert.That(alertSettings.DecreasingGoalWarningPercent, Is.EqualTo(1));
    }
}
