using LiteDB;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NUnit.Framework;
using Valt.App;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Notifications;
using Valt.App.Kernel.Queries;
using Valt.App.Modules.Budget.Transactions.DTOs;
using Valt.Core.Common;
using Valt.Core.Modules.Budget.FixedExpenses;
using Valt.Core.Modules.Budget.Transactions;
using Valt.Core.Modules.Budget.Transactions.Details;
using Valt.Infra.Mcp.Notifications;
using Valt.Infra.Mcp.Tools.Budget;
using Valt.Tests.Builders;

namespace Valt.Tests.Mcp;

[TestFixture]
public class TransactionToolsTests : IntegrationTest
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

        _localDatabase.GetTransactions().DeleteAll();
        _localDatabase.GetAccounts().DeleteAll();
        _localDatabase.GetCategories().DeleteAll();
        _localDatabase.GetFixedExpenses().DeleteAll();
        _localDatabase.GetFixedExpenseRecords().DeleteAll();
        _localDatabase.GetTransactionTerms().DeleteAll();
    }

    private (string FiatAccountId, string BtcAccountId, string CategoryId) SeedAccountsAndCategory()
    {
        var fiatAccount = FiatAccountBuilder.AnAccount()
            .WithName("Main Checking")
            .WithFiatCurrency(FiatCurrency.Usd)
            .WithValue(5000m)
            .Build();
        _localDatabase.GetAccounts().Insert(fiatAccount);

        var btcAccount = BtcAccountBuilder.AnAccount()
            .WithName("Cold Wallet")
            .WithSats(100_000)
            .Build();
        _localDatabase.GetAccounts().Insert(btcAccount);

        var category = CategoryBuilder.ACategory()
            .WithName("General")
            .Build();
        _localDatabase.GetCategories().Insert(category);

        return (fiatAccount.Id.ToString(), btcAccount.Id.ToString(), category.Id.ToString());
    }

    private async Task<string> CreateFiatExpenseAsync(
        string fiatAccountId,
        string categoryId,
        string name = "Coffee",
        decimal amount = 12.50m,
        string date = "2026-06-15")
    {
        var response = await TransactionTools.AddFiatExpense(
            _commandDispatcher,
            Substitute.For<INotificationPublisher>(),
            date,
            name,
            categoryId,
            fiatAccountId,
            amount);

        Assert.That(response, Does.Contain("created with ID: "));
        return response.Split("created with ID: ")[1].Trim();
    }

    [Test]
    public async Task GetTransactionById_ReturnsTransactionForEdit_WhenExists()
    {
        var (fiatAccountId, _, categoryId) = SeedAccountsAndCategory();
        var txId = await CreateFiatExpenseAsync(fiatAccountId, categoryId, "Lunch", 25.00m);

        var result = await TransactionTools.GetTransactionById(_queryDispatcher, txId);

        Assert.That(result, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(result!.Id, Is.EqualTo(txId));
            Assert.That(result.Name, Is.EqualTo("Lunch"));
            Assert.That(result.CategoryId, Is.EqualTo(categoryId));
            Assert.That(result.Details, Is.TypeOf<FiatTransactionDto>());
            var details = (FiatTransactionDto)result.Details;
            Assert.That(details.FromAccountId, Is.EqualTo(fiatAccountId));
            Assert.That(details.Amount, Is.EqualTo(25.00m));
            Assert.That(details.IsCredit, Is.False);
        });
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task GetTransactionById_ReturnsNull_ForMissingOrMalformedId()
    {
        var nonExistent = await TransactionTools.GetTransactionById(_queryDispatcher, ObjectId.NewObjectId().ToString());
        var malformed = await TransactionTools.GetTransactionById(_queryDispatcher, "bad-id");

        Assert.Multiple(() =>
        {
            Assert.That(nonExistent, Is.Null);
            Assert.That(malformed, Is.Null);
        });
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task GetTransactionNames_ReturnsMatchingTerms_WithoutPublishingNotification()
    {
        var (fiatAccountId, _, categoryId) = SeedAccountsAndCategory();
        await CreateFiatExpenseAsync(fiatAccountId, categoryId, "Supermarket Fresh", 80m);
        await CreateFiatExpenseAsync(fiatAccountId, categoryId, "Cinema Tickets", 30m);

        var results = await TransactionTools.GetTransactionNames(_queryDispatcher, "Supermarket");

        Assert.That(results, Has.Count.EqualTo(1));
        Assert.That(results[0].Name, Is.EqualTo("Supermarket Fresh"));
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task HasTransactionsForAccount_ReturnsExpectedBoolean_AndHandlesMalformedId()
    {
        var (fiatAccountId, emptyBtcAccountId, categoryId) = SeedAccountsAndCategory();
        await CreateFiatExpenseAsync(fiatAccountId, categoryId);

        var hasTx = await TransactionTools.HasTransactionsForAccount(_queryDispatcher, fiatAccountId);
        var emptyAccountHasTx = await TransactionTools.HasTransactionsForAccount(_queryDispatcher, emptyBtcAccountId);
        var malformedHasTx = await TransactionTools.HasTransactionsForAccount(_queryDispatcher, "bad-id");

        Assert.Multiple(() =>
        {
            Assert.That(hasTx, Is.True);
            Assert.That(emptyAccountHasTx, Is.False);
            Assert.That(malformedHasTx, Is.False);
        });
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task EditTransaction_UpdatesFiatExpense_AndPublishesNotification()
    {
        var (fiatAccountId, _, categoryId) = SeedAccountsAndCategory();
        var txId = await CreateFiatExpenseAsync(fiatAccountId, categoryId, "Old Name", 10m);

        var response = await TransactionTools.EditTransaction(
            _commandDispatcher,
            _mockPublisher,
            txId,
            "2026-06-20",
            "Updated Name",
            categoryId,
            "FiatExpense",
            fiatAccountId,
            amount: 42.75m,
            notes: "Updated note",
            excluded: true);

        Assert.That(response, Does.Not.StartWith("Error:"));
        await _mockPublisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());

        var updated = await TransactionTools.GetTransactionById(_queryDispatcher, txId);
        Assert.That(updated, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(updated!.Name, Is.EqualTo("Updated Name"));
            Assert.That(updated.Date, Is.EqualTo(new DateOnly(2026, 6, 20)));
            Assert.That(updated.Notes, Is.EqualTo("Updated note"));
            Assert.That(updated.IsExcluded, Is.True);
            var details = (FiatTransactionDto)updated.Details;
            Assert.That(details.Amount, Is.EqualTo(42.75m));
            Assert.That(details.IsCredit, Is.False);
        });
    }

    [Test]
    public async Task EditTransaction_UpdatesToFiatToBitcoinTransfer_AndPublishesNotification()
    {
        var (fiatAccountId, btcAccountId, categoryId) = SeedAccountsAndCategory();
        var txId = await CreateFiatExpenseAsync(fiatAccountId, categoryId, "Initial", 100m);

        var response = await TransactionTools.EditTransaction(
            _commandDispatcher,
            _mockPublisher,
            txId,
            "2026-06-21",
            "DCA Purchase",
            categoryId,
            "FiatToBitcoinTransfer",
            fiatAccountId,
            toAccountId: btcAccountId,
            fromFiatAmount: 250m,
            toSatsAmount: 350_000);

        Assert.That(response, Does.Not.StartWith("Error:"));
        await _mockPublisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());

        var updated = await TransactionTools.GetTransactionById(_queryDispatcher, txId);
        Assert.That(updated, Is.Not.Null);
        Assert.That(updated!.Details, Is.TypeOf<FiatToBitcoinTransferDto>());
        var transfer = (FiatToBitcoinTransferDto)updated.Details;
        Assert.Multiple(() =>
        {
            Assert.That(transfer.FromAccountId, Is.EqualTo(fiatAccountId));
            Assert.That(transfer.ToAccountId, Is.EqualTo(btcAccountId));
            Assert.That(transfer.FromFiatAmount, Is.EqualTo(250m));
            Assert.That(transfer.ToSatsAmount, Is.EqualTo(350_000));
        });
    }

    [Test]
    public async Task EditTransaction_InvalidInputsOrMissingTransaction_ReturnErrorWithoutNotification()
    {
        var (fiatAccountId, _, categoryId) = SeedAccountsAndCategory();
        var txId = await CreateFiatExpenseAsync(fiatAccountId, categoryId);

        var badType = await TransactionTools.EditTransaction(
            _commandDispatcher, _mockPublisher, txId, "2026-06-15", "Name", categoryId,
            "UnknownType", fiatAccountId, amount: 10m);

        var missingAmount = await TransactionTools.EditTransaction(
            _commandDispatcher, _mockPublisher, txId, "2026-06-15", "Name", categoryId,
            "FiatExpense", fiatAccountId);

        var badDate = await TransactionTools.EditTransaction(
            _commandDispatcher, _mockPublisher, txId, "not-a-date", "Name", categoryId,
            "FiatExpense", fiatAccountId, amount: 10m);

        var missingTx = await TransactionTools.EditTransaction(
            _commandDispatcher, _mockPublisher, ObjectId.NewObjectId().ToString(), "2026-06-15", "Name", categoryId,
            "FiatExpense", fiatAccountId, amount: 10m);

        Assert.Multiple(() =>
        {
            Assert.That(badType, Does.StartWith("Error:"));
            Assert.That(missingAmount, Does.StartWith("Error:"));
            Assert.That(badDate, Does.StartWith("Error:"));
            Assert.That(missingTx, Does.StartWith("Error:"));
        });
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task DeleteTransactionGroup_DeletesAllGroupedTransactions_AndPublishesNotification()
    {
        var (fiatAccountId, _, categoryId) = SeedAccountsAndCategory();
        var groupId = new GroupId();

        var tx1 = TransactionBuilder.ATransaction()
            .WithName("Installment 1/2")
            .WithDate(new DateOnly(2026, 6, 1))
            .WithCategoryId(new(categoryId))
            .WithGroupId(groupId)
            .AsFiatExpense(new(fiatAccountId), 50m)
            .Build();
        var tx2 = TransactionBuilder.ATransaction()
            .WithName("Installment 2/2")
            .WithDate(new DateOnly(2026, 7, 1))
            .WithCategoryId(new(categoryId))
            .WithGroupId(groupId)
            .AsFiatExpense(new(fiatAccountId), 50m)
            .Build();
        _localDatabase.GetTransactions().Insert(tx1);
        _localDatabase.GetTransactions().Insert(tx2);

        var response = await TransactionTools.DeleteTransactionGroup(
            _commandDispatcher,
            _mockPublisher,
            groupId.ToString()!);

        Assert.Multiple(() =>
        {
            Assert.That(response, Does.Not.StartWith("Error:"));
            Assert.That(response, Does.Contain("Deleted 2 transaction(s)"));
            Assert.That(_localDatabase.GetTransactions().Count(), Is.EqualTo(0));
        });
        await _mockPublisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task DeleteTransactionGroup_UnknownGroup_ReturnsErrorWithoutNotification()
    {
        var response = await TransactionTools.DeleteTransactionGroup(
            _commandDispatcher,
            _mockPublisher,
            ObjectId.NewObjectId().ToString());

        Assert.That(response, Does.StartWith("Error:"));
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task BindAndUnbindTransactionToFixedExpense_UpdatesBinding_AndPublishesNotifications()
    {
        var (fiatAccountId, _, categoryId) = SeedAccountsAndCategory();
        var txId = await CreateFiatExpenseAsync(fiatAccountId, categoryId, "Rent Payment", 1500m);

        var fixedExpense = FixedExpenseBuilder.AFixedExpenseWithCurrency(FiatCurrency.Usd)
            .WithName("Rent")
            .WithCategoryId(new(categoryId))
            .WithFixedAmountRange(1500m, FixedExpensePeriods.Monthly, new DateOnly(2026, 6, 1), 15)
            .Build();
        _localDatabase.GetFixedExpenses().Insert(fixedExpense);
        var fixedExpenseId = fixedExpense.Id.ToString();

        var bindResponse = await TransactionTools.BindTransactionToFixedExpense(
            _commandDispatcher,
            _mockPublisher,
            txId,
            fixedExpenseId,
            "2026-06-15");

        Assert.That(bindResponse, Does.Not.StartWith("Error:"));
        await _mockPublisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());

        var boundTx = await TransactionTools.GetTransactionById(_queryDispatcher, txId);
        Assert.That(boundTx?.FixedExpenseReference, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(boundTx!.FixedExpenseReference!.FixedExpenseId, Is.EqualTo(fixedExpenseId));
            Assert.That(boundTx.FixedExpenseReference.ReferenceDate, Is.EqualTo(new DateOnly(2026, 6, 15)));
        });

        var unbindResponse = await TransactionTools.UnbindTransactionFromFixedExpense(
            _commandDispatcher,
            _mockPublisher,
            txId);

        Assert.That(unbindResponse, Does.Not.StartWith("Error:"));
        await _mockPublisher.Received(2).PublishAsync(Arg.Any<McpDataChangedNotification>());

        var unboundTx = await TransactionTools.GetTransactionById(_queryDispatcher, txId);
        Assert.That(unboundTx?.FixedExpenseReference, Is.Null);
    }

    [Test]
    public async Task BindAndUnbindTransactionToFixedExpense_InvalidOrMissing_ReturnsErrorWithoutNotification()
    {
        var (fiatAccountId, _, categoryId) = SeedAccountsAndCategory();
        var txId = await CreateFiatExpenseAsync(fiatAccountId, categoryId);

        var invalidDate = await TransactionTools.BindTransactionToFixedExpense(
            _commandDispatcher,
            _mockPublisher,
            txId,
            ObjectId.NewObjectId().ToString(),
            "invalid-date");

        var missingFixedExpense = await TransactionTools.BindTransactionToFixedExpense(
            _commandDispatcher,
            _mockPublisher,
            txId,
            ObjectId.NewObjectId().ToString(),
            "2026-06-15");

        var missingTxOnUnbind = await TransactionTools.UnbindTransactionFromFixedExpense(
            _commandDispatcher,
            _mockPublisher,
            ObjectId.NewObjectId().ToString());

        Assert.Multiple(() =>
        {
            Assert.That(invalidDate, Does.StartWith("Error:"));
            Assert.That(missingFixedExpense, Does.StartWith("Error:"));
            Assert.That(missingTxOnUnbind, Does.StartWith("Error:"));
        });
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }
}
