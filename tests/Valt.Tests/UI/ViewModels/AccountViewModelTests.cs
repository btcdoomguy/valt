using System.Drawing;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Notifications;
using Valt.App.Kernel.Queries;
using Valt.App.Modules.Budget.Accounts.DTOs;
using Valt.Infra.DataAccess;
using Valt.Infra.Modules.Budget.Accounts;
using Valt.Infra.Modules.Configuration;
using Valt.Infra.Modules.Currency.Services;
using Valt.Infra.Settings;
using Valt.UI.Services;
using Valt.UI.State;
using Valt.UI.Views.Main.Tabs.Transactions;
using Valt.UI.Views.Main.Tabs.Transactions.Models;

namespace Valt.Tests.UI.ViewModels;

[TestFixture]
public class AccountViewModelTests
{
    #region IsHidden Property Tests

    [Test]
    public void Should_Return_IsHidden_False_When_Account_Is_Visible()
    {
        // Arrange
        var viewModel = new AccountViewModel(
            id: "test-id",
            type: "Fiat",
            name: "Test Account",
            visible: true,
            icon: null,
            currency: "USD",
            currencyDisplayName: "USD",
            isBtcAccount: false,
            fiatTotal: 1000m,
            satsTotal: null,
            hasFutureTotal: false,
            futureFiatTotal: null,
            futureSatsTotal: null);

        // Act & Assert
        Assert.That(viewModel.IsHidden, Is.False);
        Assert.That(viewModel.Visible, Is.True);
    }

    [Test]
    public void Should_Return_IsHidden_True_When_Account_Is_Not_Visible()
    {
        // Arrange
        var viewModel = new AccountViewModel(
            id: "test-id",
            type: "Fiat",
            name: "Test Account",
            visible: false,
            icon: null,
            currency: "USD",
            currencyDisplayName: "USD",
            isBtcAccount: false,
            fiatTotal: 1000m,
            satsTotal: null,
            hasFutureTotal: false,
            futureFiatTotal: null,
            futureSatsTotal: null);

        // Act & Assert
        Assert.That(viewModel.IsHidden, Is.True);
        Assert.That(viewModel.Visible, Is.False);
    }

    [Test]
    public void Should_Return_IsHidden_True_From_DTO_When_Account_Is_Not_Visible()
    {
        // Arrange
        var dto = new AccountSummaryDTO(
            Id: "test-id",
            Type: "Fiat",
            Name: "Test Account",
            Visible: false,
            IconId: null,
            Unicode: '\0',
            Color: Color.White,
            Currency: "USD",
            CurrencyDisplayName: "USD",
            IsBtcAccount: false,
            FiatTotal: 1000m,
            SatsTotal: null,
            HasFutureTotal: false,
            FutureFiatTotal: null,
            FutureSatsTotal: null,
            GroupId: null,
            GroupName: null);

        var viewModel = new AccountViewModel(dto);

        // Act & Assert
        Assert.That(viewModel.IsHidden, Is.True);
        Assert.That(viewModel.Visible, Is.False);
    }

    [Test]
    public void Should_Return_IsHidden_False_From_DTO_When_Account_Is_Visible()
    {
        // Arrange
        var dto = new AccountSummaryDTO(
            Id: "test-id",
            Type: "Fiat",
            Name: "Test Account",
            Visible: true,
            IconId: null,
            Unicode: '\0',
            Color: Color.White,
            Currency: "USD",
            CurrencyDisplayName: "USD",
            IsBtcAccount: false,
            FiatTotal: 1000m,
            SatsTotal: null,
            HasFutureTotal: false,
            FutureFiatTotal: null,
            FutureSatsTotal: null,
            GroupId: null,
            GroupName: null);

        var viewModel = new AccountViewModel(dto);

        // Act & Assert
        Assert.That(viewModel.IsHidden, Is.False);
        Assert.That(viewModel.Visible, Is.True);
    }

    #endregion

    #region AccountGroupHeaderViewModel & Safe Mode Tests

    [Test]
    public void AccountGroupHeader_Should_Redact_FormattedTotal_When_SecureModeEnabled_Toggles()
    {
        var header = new AccountGroupHeaderViewModel("g1", "Banks", 1250m, "USD", isBtcTotal: false, secureModeEnabled: false);

        Assert.That(header.FormattedTotal, Does.Contain("1,250").Or.Contain("1.250"));

        header.SecureModeEnabled = true;
        Assert.That(header.FormattedTotal, Is.EqualTo("---"));

        header.SecureModeEnabled = false;
        Assert.That(header.FormattedTotal, Is.Not.EqualTo("---"));
    }

    [Test]
    public void TransactionsViewModel_Should_Update_AccountGroupHeader_SecureMode_When_SecureModeState_Changes()
    {
        try
        {
            var localDb = Substitute.For<ILocalDatabase>();
            var notifier = Substitute.For<INotificationPublisher>();
            var configManager = Substitute.For<IConfigurationManager>();
            var queryDispatcher = Substitute.For<IQueryDispatcher>();
            var secureModeState = new SecureModeState();
            var ratesState = new RatesState();
            var currencySettings = new CurrencySettings(localDb, notifier);
            var displaySettings = new DisplaySettings(localDb, notifier);
            var orderManager = new AccountDisplayOrderManager(localDb);
            var accountsTotalState = new AccountsTotalState(
                currencySettings,
                ratesState,
                new CustomBtcPriceState(),
                queryDispatcher,
                Substitute.For<ILogger<AccountsTotalState>>());
            var tabFactory = Substitute.For<ITransactionTabFactory>();
            tabFactory.Create(Arg.Any<TransactionsTabNames>()).Returns((Valt.UI.Base.ValtViewModel)null!);

            var vm = new TransactionsViewModel(
                Substitute.For<ICommandDispatcher>(),
                queryDispatcher,
                Substitute.For<IModalFactory>(),
                accountsTotalState,
                ratesState,
                currencySettings,
                displaySettings,
                orderManager,
                new FilterState(),
                tabFactory,
                Substitute.For<ILogger<TransactionsViewModel>>(),
                secureModeState,
                Substitute.For<ICurrencyConversionService>(),
                configManager);

            var groupHeader = new AccountGroupHeaderViewModel("g1", "Investments", 5000m, "USD", isBtcTotal: false, secureModeEnabled: false);
            vm.AccountListItems.Add(groupHeader);

            secureModeState.IsEnabled = true;

            Assert.That(groupHeader.SecureModeEnabled, Is.True);
            Assert.That(groupHeader.FormattedTotal, Is.EqualTo("---"));

            secureModeState.IsEnabled = false;

            Assert.That(groupHeader.SecureModeEnabled, Is.False);
            Assert.That(groupHeader.FormattedTotal, Is.Not.EqualTo("---"));
        }
        finally
        {
            WeakReferenceMessenger.Default.Reset();
        }
    }

    #endregion
}
