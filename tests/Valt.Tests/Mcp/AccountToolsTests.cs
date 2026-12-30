using LiteDB;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NUnit.Framework;
using Valt.App;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Notifications;
using Valt.App.Kernel.Queries;
using Valt.Core.Common;
using Valt.Core.Modules.Budget.Accounts;
using Valt.Infra.Mcp.Notifications;
using Valt.Infra.Mcp.Tools.Budget;
using Valt.Tests.Builders;

namespace Valt.Tests.Mcp;

[TestFixture]
public class AccountToolsTests : IntegrationTest
{
    private IQueryDispatcher _queryDispatcher = null!;
    private ICommandDispatcher _commandDispatcher = null!;
    private INotificationPublisher _mockPublisher = null!;

    [OneTimeSetUp]
    public void AddApplicationLayer()
    {
        _serviceCollection.AddValtApp();
        RebuildServiceProvider();
    }

    [SetUp]
    public new void SetUp()
    {
        _queryDispatcher = _serviceProvider.GetRequiredService<IQueryDispatcher>();
        _commandDispatcher = _serviceProvider.GetRequiredService<ICommandDispatcher>();
        _mockPublisher = Substitute.For<INotificationPublisher>();

        _localDatabase.GetAccounts().DeleteAll();
        _localDatabase.GetAccountGroups().DeleteAll();
        _localDatabase.GetTransactions().DeleteAll();
    }

    [Test]
    public async Task GetAccountSummaries_FiltersHiddenByDefault_AndIncludesWhenRequested_WithoutNotification()
    {
        var visibleAccount = FiatAccountBuilder.AnAccount()
            .WithName("Checking")
            .WithFiatCurrency(FiatCurrency.Usd)
            .WithValue(1000m)
            .WithVisible(true)
            .Build();
        var hiddenAccount = FiatAccountBuilder.AnAccount()
            .WithName("Hidden Vault")
            .WithFiatCurrency(FiatCurrency.Usd)
            .WithValue(500m)
            .WithVisible(false)
            .Build();
        _localDatabase.GetAccounts().Insert(visibleAccount);
        _localDatabase.GetAccounts().Insert(hiddenAccount);

        var defaultSummaries = await AccountTools.GetAccountSummaries(_queryDispatcher, showHiddenAccounts: false);
        var allSummaries = await AccountTools.GetAccountSummaries(_queryDispatcher, showHiddenAccounts: true);

        Assert.Multiple(() =>
        {
            Assert.That(defaultSummaries.Items, Has.Count.EqualTo(1));
            Assert.That(defaultSummaries.Items[0].Name, Is.EqualTo("Checking"));
            Assert.That(allSummaries.Items, Has.Count.EqualTo(2));
        });
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task ChangeAccountVisibility_TogglesVisibility_AndPublishesNotification()
    {
        var account = FiatAccountBuilder.AnAccount()
            .WithName("Savings")
            .WithVisible(true)
            .Build();
        _localDatabase.GetAccounts().Insert(account);

        var hideResponse = await AccountTools.ChangeAccountVisibility(
            _commandDispatcher,
            _mockPublisher,
            account.Id.ToString(),
            visible: false);

        Assert.That(hideResponse, Does.Not.StartWith("Error:"));
        await _mockPublisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());

        var updated = await AccountTools.GetAccount(_queryDispatcher, account.Id.ToString());
        Assert.That(updated, Is.Not.Null);
        Assert.That(updated!.Visible, Is.False);

        var showResponse = await AccountTools.ChangeAccountVisibility(
            _commandDispatcher,
            _mockPublisher,
            account.Id.ToString(),
            visible: true);

        Assert.That(showResponse, Does.Not.StartWith("Error:"));
        await _mockPublisher.Received(2).PublishAsync(Arg.Any<McpDataChangedNotification>());

        var reShown = await AccountTools.GetAccount(_queryDispatcher, account.Id.ToString());
        Assert.That(reShown!.Visible, Is.True);
    }

    [Test]
    public async Task ChangeAccountVisibility_WhenNotFound_ReturnsError_AndDoesNotPublishNotification()
    {
        var response = await AccountTools.ChangeAccountVisibility(
            _commandDispatcher,
            _mockPublisher,
            ObjectId.NewObjectId().ToString(),
            visible: false);

        Assert.That(response, Does.StartWith("Error:"));
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task CreateAccountGroup_WithSupportedCurrencies_CreatesGroups_AndPublishesNotifications()
    {
        var usdResponse = await AccountTools.CreateAccountGroup(_commandDispatcher, _mockPublisher, "Daily", "USD");
        var btcResponse = await AccountTools.CreateAccountGroup(_commandDispatcher, _mockPublisher, "Cold", "BTC");
        var defaultResponse = await AccountTools.CreateAccountGroup(_commandDispatcher, _mockPublisher, "Other", null);

        Assert.Multiple(() =>
        {
            Assert.That(usdResponse, Does.StartWith("Account group created with ID: "));
            Assert.That(btcResponse, Does.StartWith("Account group created with ID: "));
            Assert.That(defaultResponse, Does.StartWith("Account group created with ID: "));
        });
        await _mockPublisher.Received(3).PublishAsync(Arg.Any<McpDataChangedNotification>());

        var groups = await AccountTools.GetAccountGroups(_queryDispatcher);
        Assert.That(groups, Has.Count.EqualTo(3));
    }

    [Test]
    public async Task CreateAccountGroup_WithEmptyName_ReturnsError_AndDoesNotPublishNotification()
    {
        var response = await AccountTools.CreateAccountGroup(_commandDispatcher, _mockPublisher, "", "USD");

        Assert.That(response, Does.StartWith("Error:"));
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task EditAccountGroup_UpdatesNameAndTotalCurrency_AndPublishesNotification()
    {
        var group = AccountGroupBuilder.AGroup()
            .WithName("Old Group")
            .WithTotalCurrency(AccountGroupTotalCurrency.DefaultFiat())
            .BuildEntity();
        _localDatabase.GetAccountGroups().Insert(group);

        var response = await AccountTools.EditAccountGroup(
            _commandDispatcher,
            _mockPublisher,
            group.Id.ToString(),
            "Renamed Group",
            "BTC");

        Assert.That(response, Does.Not.StartWith("Error:"));
        await _mockPublisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());

        var groups = await AccountTools.GetAccountGroups(_queryDispatcher);
        Assert.That(groups, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(groups[0].Name, Is.EqualTo("Renamed Group"));
            Assert.That(groups[0].TotalCurrency, Is.EqualTo("BTC"));
        });
    }

    [Test]
    public async Task EditAccountGroup_WhenNotFound_ReturnsError_AndDoesNotPublishNotification()
    {
        var response = await AccountTools.EditAccountGroup(
            _commandDispatcher,
            _mockPublisher,
            ObjectId.NewObjectId().ToString(),
            "Missing",
            "DEFAULT");

        Assert.That(response, Does.StartWith("Error:"));
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task DeleteAccountGroup_DeletesGroup_AndPublishesNotification()
    {
        var group = AccountGroupBuilder.AGroup().WithName("Temp Group").BuildEntity();
        _localDatabase.GetAccountGroups().Insert(group);

        var response = await AccountTools.DeleteAccountGroup(
            _commandDispatcher,
            _mockPublisher,
            group.Id.ToString());

        Assert.That(response, Does.Not.StartWith("Error:"));
        await _mockPublisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());

        var groups = await AccountTools.GetAccountGroups(_queryDispatcher);
        Assert.That(groups, Is.Empty);
    }

    [Test]
    public async Task DeleteAccountGroup_WhenNotFound_ReturnsError_AndDoesNotPublishNotification()
    {
        var response = await AccountTools.DeleteAccountGroup(
            _commandDispatcher,
            _mockPublisher,
            ObjectId.NewObjectId().ToString());

        Assert.That(response, Does.StartWith("Error:"));
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task MoveAccountToGroup_AssignsAndRemovesGroup_AndPublishesNotifications()
    {
        var group = AccountGroupBuilder.AGroup().WithName("Banks").BuildEntity();
        _localDatabase.GetAccountGroups().Insert(group);
        var account = FiatAccountBuilder.AnAccount().WithName("Main Checking").Build();
        _localDatabase.GetAccounts().Insert(account);

        var assignResponse = await AccountTools.MoveAccountToGroup(
            _commandDispatcher,
            _mockPublisher,
            account.Id.ToString(),
            group.Id.ToString());

        Assert.That(assignResponse, Does.Not.StartWith("Error:"));
        await _mockPublisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());

        var assigned = await AccountTools.GetAccount(_queryDispatcher, account.Id.ToString());
        Assert.That(assigned!.GroupId, Is.EqualTo(group.Id.ToString()));

        var removeResponse = await AccountTools.MoveAccountToGroup(
            _commandDispatcher,
            _mockPublisher,
            account.Id.ToString(),
            "");

        Assert.That(removeResponse, Does.Not.StartWith("Error:"));
        await _mockPublisher.Received(2).PublishAsync(Arg.Any<McpDataChangedNotification>());

        var removed = await AccountTools.GetAccount(_queryDispatcher, account.Id.ToString());
        Assert.That(removed!.GroupId, Is.Null);
    }

    [Test]
    public async Task MoveAccountToGroup_WhenAccountOrGroupMissing_ReturnsError_AndDoesNotPublishNotification()
    {
        var group = AccountGroupBuilder.AGroup().WithName("Banks").BuildEntity();
        _localDatabase.GetAccountGroups().Insert(group);
        var account = FiatAccountBuilder.AnAccount().WithName("Main Checking").Build();
        _localDatabase.GetAccounts().Insert(account);

        var missingAccountResp = await AccountTools.MoveAccountToGroup(
            _commandDispatcher,
            _mockPublisher,
            ObjectId.NewObjectId().ToString(),
            group.Id.ToString());
        var missingGroupResp = await AccountTools.MoveAccountToGroup(
            _commandDispatcher,
            _mockPublisher,
            account.Id.ToString(),
            ObjectId.NewObjectId().ToString());

        Assert.Multiple(() =>
        {
            Assert.That(missingAccountResp, Does.StartWith("Error:"));
            Assert.That(missingGroupResp, Does.StartWith("Error:"));
        });
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task MoveAccount_ReordersWithinGroup_AndPublishesNotification()
    {
        var group = AccountGroupBuilder.AGroup().WithName("Ordered").BuildEntity();
        _localDatabase.GetAccountGroups().Insert(group);

        var first = FiatAccountBuilder.AnAccount().WithName("First").WithGroupId(new(group.Id.ToString())).Build();
        first.DisplayOrder = 0;
        var second = FiatAccountBuilder.AnAccount().WithName("Second").WithGroupId(new(group.Id.ToString())).Build();
        second.DisplayOrder = 1;
        _localDatabase.GetAccounts().Insert(first);
        _localDatabase.GetAccounts().Insert(second);

        var response = await AccountTools.MoveAccount(
            _commandDispatcher,
            _mockPublisher,
            second.Id.ToString(),
            0);

        Assert.That(response, Does.Not.StartWith("Error:"));
        await _mockPublisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());

        var updatedSecond = _localDatabase.GetAccounts().FindById(second.Id);
        Assert.That(updatedSecond!.DisplayOrder, Is.EqualTo(0));
    }

    [Test]
    public async Task MoveAccount_WhenNegativeDisplayOrderOrMissingAccount_ReturnsError_AndDoesNotPublishNotification()
    {
        var account = FiatAccountBuilder.AnAccount().WithName("Solo").Build();
        _localDatabase.GetAccounts().Insert(account);

        var negativeResp = await AccountTools.MoveAccount(
            _commandDispatcher,
            _mockPublisher,
            account.Id.ToString(),
            -1);
        var missingResp = await AccountTools.MoveAccount(
            _commandDispatcher,
            _mockPublisher,
            ObjectId.NewObjectId().ToString(),
            0);

        Assert.Multiple(() =>
        {
            Assert.That(negativeResp, Does.StartWith("Error:"));
            Assert.That(missingResp, Does.StartWith("Error:"));
        });
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task MoveAccountGroup_ReordersGroups_AndPublishesNotification()
    {
        var group1 = AccountGroupBuilder.AGroup().WithName("Group 1").WithDisplayOrder(0).BuildEntity();
        var group2 = AccountGroupBuilder.AGroup().WithName("Group 2").WithDisplayOrder(1).BuildEntity();
        _localDatabase.GetAccountGroups().Insert(group1);
        _localDatabase.GetAccountGroups().Insert(group2);

        var response = await AccountTools.MoveAccountGroup(
            _commandDispatcher,
            _mockPublisher,
            group2.Id.ToString(),
            0);

        Assert.That(response, Does.Not.StartWith("Error:"));
        await _mockPublisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());

        var groups = await AccountTools.GetAccountGroups(_queryDispatcher);
        var moved = groups.First(g => g.Id == group2.Id.ToString());
        Assert.That(moved.DisplayOrder, Is.EqualTo(0));
    }

    [Test]
    public async Task MoveAccountGroup_WhenNegativeDisplayOrderOrMissingGroup_ReturnsError_AndDoesNotPublishNotification()
    {
        var group = AccountGroupBuilder.AGroup().WithName("Group 1").WithDisplayOrder(0).BuildEntity();
        _localDatabase.GetAccountGroups().Insert(group);

        var negativeResp = await AccountTools.MoveAccountGroup(
            _commandDispatcher,
            _mockPublisher,
            group.Id.ToString(),
            -1);
        var missingResp = await AccountTools.MoveAccountGroup(
            _commandDispatcher,
            _mockPublisher,
            ObjectId.NewObjectId().ToString(),
            0);

        Assert.Multiple(() =>
        {
            Assert.That(negativeResp, Does.StartWith("Error:"));
            Assert.That(missingResp, Does.StartWith("Error:"));
        });
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }
}
