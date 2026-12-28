using System.ComponentModel;
using System.Globalization;
using ModelContextProtocol.Server;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Queries;
using Valt.App.Modules.Budget.Transactions.Commands.AddTransaction;
using Valt.App.Modules.Budget.Transactions.Commands.BindTransactionToFixedExpense;
using Valt.App.Modules.Budget.Transactions.Commands.BulkEditTransactions;
using Valt.App.Modules.Budget.Transactions.Commands.DeleteTransaction;
using Valt.App.Modules.Budget.Transactions.Commands.DeleteTransactionGroup;
using Valt.App.Modules.Budget.Transactions.Commands.EditTransaction;
using Valt.App.Modules.Budget.Transactions.Commands.SetTransactionExclusion;
using Valt.App.Modules.Budget.Transactions.Commands.UnbindTransactionFromFixedExpense;
using Valt.App.Modules.Budget.Transactions.DTOs;
using Valt.App.Modules.Budget.Transactions.Queries.GetTransactionById;
using Valt.App.Modules.Budget.Transactions.Queries.GetTransactionNames;
using Valt.App.Modules.Budget.Transactions.Queries.GetTransactions;
using Valt.App.Modules.Budget.Transactions.Queries.HasTransactionsForAccount;
using Valt.App.Kernel.Notifications;
using Valt.Infra.Mcp.Notifications;

namespace Valt.Infra.Mcp.Tools.Budget;

/// <summary>
/// MCP tools for transaction management.
/// </summary>
[McpServerToolType]
public class TransactionTools
{
    /// <summary>
    /// Gets transactions with optional filtering.
    /// </summary>
    [McpServerTool, Description("Get transactions with optional filtering by date, account, category, or search term")]
    public static async Task<TransactionsDTO> GetTransactions(
        IQueryDispatcher dispatcher,
        [Description("Start date filter (format: yyyy-MM-dd)")] string? fromDate = null,
        [Description("End date filter (format: yyyy-MM-dd)")] string? toDate = null,
        [Description("Filter by account IDs (comma-separated)")] string? accountIds = null,
        [Description("Filter by category IDs (comma-separated)")] string? categoryIds = null,
        [Description("Search term for transaction names")] string? searchTerm = null)
    {
        var query = new GetTransactionsQuery
        {
            From = ParseDate(fromDate),
            To = ParseDate(toDate),
            AccountIds = ParseIds(accountIds),
            CategoryIds = ParseIds(categoryIds),
            SearchTerm = searchTerm
        };

        return await dispatcher.DispatchAsync(query);
    }

    /// <summary>
    /// Adds a fiat expense transaction.
    /// </summary>
    [McpServerTool, Description("Add a fiat expense transaction (money leaving a fiat account)")]
    public static Task<string> AddFiatExpense(
        ICommandDispatcher dispatcher,
        INotificationPublisher publisher,
        [Description("Transaction date (format: yyyy-MM-dd)")] string date,
        [Description("Transaction name/description")] string name,
        [Description("Category ID")] string categoryId,
        [Description("Account ID (the fiat account to debit)")] string accountId,
        [Description("Amount (positive value)")] decimal amount,
        [Description("Optional notes")] string? notes = null,
        [Description("Exclude from reports and goals (wealth transfers)")] bool excluded = false)
    {
        return ExecuteAddTransactionAsync(
            dispatcher,
            publisher,
            date,
            name,
            categoryId,
            notes,
            excluded,
            new FiatTransactionDto
            {
                FromAccountId = accountId,
                Amount = amount,
                IsCredit = false
            },
            "Expense transaction");
    }

    /// <summary>
    /// Adds a fiat income transaction.
    /// </summary>
    [McpServerTool, Description("Add a fiat income transaction (money entering a fiat account)")]
    public static Task<string> AddFiatIncome(
        ICommandDispatcher dispatcher,
        INotificationPublisher publisher,
        [Description("Transaction date (format: yyyy-MM-dd)")] string date,
        [Description("Transaction name/description")] string name,
        [Description("Category ID")] string categoryId,
        [Description("Account ID (the fiat account to credit)")] string accountId,
        [Description("Amount (positive value)")] decimal amount,
        [Description("Optional notes")] string? notes = null,
        [Description("Exclude from reports and goals (wealth transfers)")] bool excluded = false)
    {
        return ExecuteAddTransactionAsync(
            dispatcher,
            publisher,
            date,
            name,
            categoryId,
            notes,
            excluded,
            new FiatTransactionDto
            {
                FromAccountId = accountId,
                Amount = amount,
                IsCredit = true
            },
            "Income transaction");
    }

    /// <summary>
    /// Adds a fiat to fiat transfer transaction.
    /// </summary>
    [McpServerTool, Description("Add a transfer between two fiat accounts")]
    public static Task<string> AddFiatToFiatTransfer(
        ICommandDispatcher dispatcher,
        INotificationPublisher publisher,
        [Description("Transaction date (format: yyyy-MM-dd)")] string date,
        [Description("Transaction name/description")] string name,
        [Description("Category ID")] string categoryId,
        [Description("Source account ID")] string fromAccountId,
        [Description("Amount leaving source account")] decimal fromAmount,
        [Description("Destination account ID")] string toAccountId,
        [Description("Amount entering destination account")] decimal toAmount,
        [Description("Optional notes")] string? notes = null,
        [Description("Exclude from reports and goals (wealth transfers)")] bool excluded = false)
    {
        return ExecuteAddTransactionAsync(
            dispatcher,
            publisher,
            date,
            name,
            categoryId,
            notes,
            excluded,
            new FiatToFiatTransferDto
            {
                FromAccountId = fromAccountId,
                FromAmount = fromAmount,
                ToAccountId = toAccountId,
                ToAmount = toAmount
            },
            "Transfer transaction");
    }

    /// <summary>
    /// Adds a Bitcoin expense transaction.
    /// </summary>
    [McpServerTool, Description("Add a Bitcoin expense transaction (sats leaving a BTC account)")]
    public static Task<string> AddBitcoinExpense(
        ICommandDispatcher dispatcher,
        INotificationPublisher publisher,
        [Description("Transaction date (format: yyyy-MM-dd)")] string date,
        [Description("Transaction name/description")] string name,
        [Description("Category ID")] string categoryId,
        [Description("BTC Account ID")] string accountId,
        [Description("Amount in satoshis")] long amountSats,
        [Description("Optional notes")] string? notes = null,
        [Description("Exclude from reports and goals (wealth transfers)")] bool excluded = false)
    {
        return ExecuteAddTransactionAsync(
            dispatcher,
            publisher,
            date,
            name,
            categoryId,
            notes,
            excluded,
            new BitcoinTransactionDto
            {
                FromAccountId = accountId,
                AmountSats = amountSats,
                IsCredit = false
            },
            "Bitcoin expense transaction");
    }

    /// <summary>
    /// Adds a Bitcoin income transaction.
    /// </summary>
    [McpServerTool, Description("Add a Bitcoin income transaction (sats entering a BTC account)")]
    public static Task<string> AddBitcoinIncome(
        ICommandDispatcher dispatcher,
        INotificationPublisher publisher,
        [Description("Transaction date (format: yyyy-MM-dd)")] string date,
        [Description("Transaction name/description")] string name,
        [Description("Category ID")] string categoryId,
        [Description("BTC Account ID")] string accountId,
        [Description("Amount in satoshis")] long amountSats,
        [Description("Optional notes")] string? notes = null,
        [Description("Exclude from reports and goals (wealth transfers)")] bool excluded = false)
    {
        return ExecuteAddTransactionAsync(
            dispatcher,
            publisher,
            date,
            name,
            categoryId,
            notes,
            excluded,
            new BitcoinTransactionDto
            {
                FromAccountId = accountId,
                AmountSats = amountSats,
                IsCredit = true
            },
            "Bitcoin income transaction");
    }

    /// <summary>
    /// Adds a fiat to Bitcoin purchase transaction.
    /// </summary>
    [McpServerTool, Description("Add a Bitcoin purchase (fiat leaves, BTC enters)")]
    public static Task<string> AddBitcoinPurchase(
        ICommandDispatcher dispatcher,
        INotificationPublisher publisher,
        [Description("Transaction date (format: yyyy-MM-dd)")] string date,
        [Description("Transaction name/description")] string name,
        [Description("Category ID")] string categoryId,
        [Description("Fiat account ID (where money leaves)")] string fiatAccountId,
        [Description("Fiat amount spent")] decimal fiatAmount,
        [Description("BTC account ID (where sats arrive)")] string btcAccountId,
        [Description("Satoshis received")] long satsAmount,
        [Description("Optional notes")] string? notes = null,
        [Description("Exclude from reports and goals (wealth transfers)")] bool excluded = false)
    {
        return ExecuteAddTransactionAsync(
            dispatcher,
            publisher,
            date,
            name,
            categoryId,
            notes,
            excluded,
            new FiatToBitcoinTransferDto
            {
                FromAccountId = fiatAccountId,
                FromFiatAmount = fiatAmount,
                ToAccountId = btcAccountId,
                ToSatsAmount = satsAmount
            },
            "Bitcoin purchase transaction");
    }

    private static async Task<string> ExecuteAddTransactionAsync(
        ICommandDispatcher dispatcher,
        INotificationPublisher publisher,
        string date,
        string name,
        string categoryId,
        string? notes,
        bool excluded,
        TransactionDetailsDto details,
        string successLabel)
    {
        var parsedDate = DateOnly.Parse(date);

        var result = await dispatcher.DispatchAsync(new AddTransactionCommand
        {
            Date = parsedDate,
            Name = name,
            CategoryId = categoryId,
            Notes = notes,
            IsExcluded = excluded,
            Details = details
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error?.Message ?? "Unknown error"}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"{successLabel} created with ID: {result.Value!.TransactionId}";
    }

    /// <summary>
    /// Deletes a transaction.
    /// </summary>
    [McpServerTool, Description("Delete a transaction")]
    public static async Task<string> DeleteTransaction(
        ICommandDispatcher dispatcher,
        INotificationPublisher publisher,
        [Description("The transaction ID to delete")] string transactionId)
    {
        var result = await dispatcher.DispatchAsync(new DeleteTransactionCommand
        {
            TransactionId = transactionId
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error?.Message ?? "Unknown error"}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Transaction {transactionId} deleted successfully";
    }

    /// <summary>
    /// Sets or clears the exclusion flag of a transaction (excluded transactions are hidden from reports and goals).
    /// </summary>
    [McpServerTool, Description("Set or clear a transaction's exclusion flag (excluded from reports and goals)")]
    public static async Task<string> SetTransactionExcluded(
        ICommandDispatcher dispatcher,
        INotificationPublisher publisher,
        [Description("Transaction ID")] string transactionId,
        [Description("Exclude from reports and goals")] bool excluded)
    {
        var result = await dispatcher.DispatchAsync(new SetTransactionExclusionCommand
        {
            TransactionId = transactionId,
            IsExcluded = excluded
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error?.Message ?? "Unknown error"}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Transaction {transactionId} exclusion set to {excluded}";
    }

    /// <summary>
    /// Bulk edits multiple transactions, optionally renaming them and/or changing their category.
    /// </summary>
    [McpServerTool, Description("Bulk edit multiple transactions: rename, change category, or both")]
    public static async Task<string> BulkEditTransactions(
        ICommandDispatcher dispatcher,
        INotificationPublisher publisher,
        [Description("Comma-separated transaction IDs to edit")] string transactionIds,
        [Description("Optional new name for all selected transactions")] string? newName = null,
        [Description("Optional new category ID for all selected transactions")] string? newCategoryId = null)
    {
        var ids = ParseIds(transactionIds);
        if (ids is null || ids.Length == 0)
        {
            return "Error: At least one transaction ID is required.";
        }

        var result = await dispatcher.DispatchAsync(new BulkEditTransactionsCommand
        {
            TransactionIds = ids,
            NewName = newName,
            NewCategoryId = newCategoryId
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error?.Message ?? "Unknown error"}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Updated {result.Value.UpdatedCount} transaction(s).";
    }

    /// <summary>
    /// Gets a single transaction by its ID for editing.
    /// </summary>
    [McpServerTool, Description("Get a single transaction by its ID")]
    public static async Task<TransactionForEditDTO?> GetTransactionById(
        IQueryDispatcher dispatcher,
        [Description("The transaction ID")] string transactionId)
    {
        if (!IsValidObjectId(transactionId))
        {
            return null;
        }

        return await dispatcher.DispatchAsync(new GetTransactionByIdQuery
        {
            TransactionId = transactionId
        });
    }

    /// <summary>
    /// Searches transaction names for autocomplete suggestions.
    /// </summary>
    [McpServerTool, Description("Search transaction names for autocomplete suggestions")]
    public static async Task<IReadOnlyList<TransactionNameSearchDTO>> GetTransactionNames(
        IQueryDispatcher dispatcher,
        [Description("Search term to match transaction names")] string searchTerm)
    {
        return await dispatcher.DispatchAsync(new GetTransactionNamesQuery
        {
            SearchTerm = searchTerm
        });
    }

    /// <summary>
    /// Checks whether an account has any associated transactions.
    /// </summary>
    [McpServerTool, Description("Check if an account has any transactions")]
    public static async Task<bool> HasTransactionsForAccount(
        IQueryDispatcher dispatcher,
        [Description("The account ID")] string accountId)
    {
        if (!IsValidObjectId(accountId))
        {
            return false;
        }

        return await dispatcher.DispatchAsync(new HasTransactionsForAccountQuery
        {
            AccountId = accountId
        });
    }

    /// <summary>
    /// Edits an existing transaction.
    /// </summary>
    [McpServerTool, Description("Edit an existing transaction")]
    public static async Task<string> EditTransaction(
        ICommandDispatcher dispatcher,
        INotificationPublisher publisher,
        [Description("The transaction ID to edit")] string transactionId,
        [Description("Transaction date (format: yyyy-MM-dd)")] string date,
        [Description("Transaction name/description")] string name,
        [Description("Category ID")] string categoryId,
        [Description("Discriminator: FiatExpense, FiatIncome, BitcoinExpense, BitcoinIncome, FiatToFiatTransfer, BitcoinToBitcoinTransfer, FiatToBitcoinTransfer, or BitcoinToFiatTransfer")] string transactionType,
        [Description("Source account ID")] string fromAccountId,
        [Description("Fiat amount (for FiatExpense / FiatIncome)")] decimal? amount = null,
        [Description("Satoshis amount (for BitcoinExpense / BitcoinIncome / BitcoinToBitcoinTransfer)")] long? amountSats = null,
        [Description("Destination account ID (for transfers)")] string? toAccountId = null,
        [Description("Source fiat amount (for FiatToFiatTransfer)")] decimal? fromAmount = null,
        [Description("Destination fiat amount (for FiatToFiatTransfer)")] decimal? toAmount = null,
        [Description("Source fiat amount (for FiatToBitcoinTransfer)")] decimal? fromFiatAmount = null,
        [Description("Destination satoshis (for FiatToBitcoinTransfer)")] long? toSatsAmount = null,
        [Description("Source satoshis (for BitcoinToFiatTransfer)")] long? fromSatsAmount = null,
        [Description("Destination fiat amount (for BitcoinToFiatTransfer)")] decimal? toFiatAmount = null,
        [Description("Optional notes")] string? notes = null,
        [Description("Optional fixed expense ID to bind")] string? fixedExpenseId = null,
        [Description("Optional fixed expense reference date (format: yyyy-MM-dd)")] string? fixedExpenseReferenceDate = null,
        [Description("Exclude from reports and goals")] bool excluded = false)
    {
        if (!TryParseDate(date, out var parsedDate))
        {
            return "Error: Invalid date format (expected yyyy-MM-dd).";
        }

        DateOnly? parsedFixedExpenseRefDate = null;
        if (!string.IsNullOrWhiteSpace(fixedExpenseReferenceDate))
        {
            if (!TryParseDate(fixedExpenseReferenceDate, out var parsedRefDate))
            {
                return "Error: Invalid fixedExpenseReferenceDate format (expected yyyy-MM-dd).";
            }

            parsedFixedExpenseRefDate = parsedRefDate;
        }

        var (details, detailsError) = BuildTransactionDetails(
            transactionType,
            fromAccountId,
            amount,
            amountSats,
            toAccountId,
            fromAmount,
            toAmount,
            fromFiatAmount,
            toSatsAmount,
            fromSatsAmount,
            toFiatAmount);

        if (details is null)
        {
            return detailsError ?? "Error: Invalid transaction details.";
        }

        var result = await dispatcher.DispatchAsync(new EditTransactionCommand
        {
            TransactionId = transactionId,
            Date = parsedDate,
            Name = name,
            CategoryId = categoryId,
            Details = details,
            Notes = notes,
            FixedExpenseId = string.IsNullOrWhiteSpace(fixedExpenseId) ? null : fixedExpenseId,
            FixedExpenseReferenceDate = parsedFixedExpenseRefDate,
            IsExcluded = excluded
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error?.Message ?? "Unknown error"}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Transaction {transactionId} updated successfully.";
    }

    /// <summary>
    /// Deletes all transactions belonging to a transaction group.
    /// </summary>
    [McpServerTool, Description("Delete all transactions in a transaction group")]
    public static async Task<string> DeleteTransactionGroup(
        ICommandDispatcher dispatcher,
        INotificationPublisher publisher,
        [Description("The transaction group ID to delete")] string groupId)
    {
        var result = await dispatcher.DispatchAsync(new DeleteTransactionGroupCommand
        {
            GroupId = groupId
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error?.Message ?? "Unknown error"}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Deleted {result.Value.DeletedCount} transaction(s) in group {groupId}.";
    }

    /// <summary>
    /// Binds a transaction to a fixed expense for a specific reference date.
    /// </summary>
    [McpServerTool, Description("Bind a transaction to a fixed expense")]
    public static async Task<string> BindTransactionToFixedExpense(
        ICommandDispatcher dispatcher,
        INotificationPublisher publisher,
        [Description("The transaction ID")] string transactionId,
        [Description("The fixed expense ID")] string fixedExpenseId,
        [Description("Fixed expense reference date (format: yyyy-MM-dd)")] string referenceDate)
    {
        if (!TryParseDate(referenceDate, out var parsedRefDate))
        {
            return "Error: Invalid referenceDate format (expected yyyy-MM-dd).";
        }

        var result = await dispatcher.DispatchAsync(new BindTransactionToFixedExpenseCommand
        {
            TransactionId = transactionId,
            FixedExpenseId = fixedExpenseId,
            ReferenceDate = parsedRefDate
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error?.Message ?? "Unknown error"}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Transaction {transactionId} bound to fixed expense {fixedExpenseId}.";
    }

    /// <summary>
    /// Unbinds a transaction from its fixed expense.
    /// </summary>
    [McpServerTool, Description("Unbind a transaction from its fixed expense")]
    public static async Task<string> UnbindTransactionFromFixedExpense(
        ICommandDispatcher dispatcher,
        INotificationPublisher publisher,
        [Description("The transaction ID")] string transactionId)
    {
        var result = await dispatcher.DispatchAsync(new UnbindTransactionFromFixedExpenseCommand
        {
            TransactionId = transactionId
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error?.Message ?? "Unknown error"}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Transaction {transactionId} unbound from fixed expense.";
    }

    private static bool IsValidObjectId(string? id)
    {
        return !string.IsNullOrEmpty(id) && id.Length == 24 && id.All(Uri.IsHexDigit);
    }

    private static bool TryParseDate(string? dateString, out DateOnly parsedDate)
    {
        if (DateOnly.TryParseExact(dateString, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out parsedDate))
        {
            return true;
        }

        return DateOnly.TryParse(dateString, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsedDate);
    }

    private static (TransactionDetailsDto? Details, string? Error) BuildTransactionDetails(
        string transactionType,
        string fromAccountId,
        decimal? amount,
        long? amountSats,
        string? toAccountId,
        decimal? fromAmount,
        decimal? toAmount,
        decimal? fromFiatAmount,
        long? toSatsAmount,
        long? fromSatsAmount,
        decimal? toFiatAmount)
    {
        return transactionType.Trim().ToUpperInvariant() switch
        {
            "FIATEXPENSE" => amount.HasValue
                ? (new FiatTransactionDto { FromAccountId = fromAccountId, Amount = amount.Value, IsCredit = false }, null)
                : (null, "Error: 'amount' is required for FiatExpense."),
            "FIATINCOME" => amount.HasValue
                ? (new FiatTransactionDto { FromAccountId = fromAccountId, Amount = amount.Value, IsCredit = true }, null)
                : (null, "Error: 'amount' is required for FiatIncome."),
            "BITCOINEXPENSE" => amountSats.HasValue
                ? (new BitcoinTransactionDto { FromAccountId = fromAccountId, AmountSats = amountSats.Value, IsCredit = false }, null)
                : (null, "Error: 'amountSats' is required for BitcoinExpense."),
            "BITCOININCOME" => amountSats.HasValue
                ? (new BitcoinTransactionDto { FromAccountId = fromAccountId, AmountSats = amountSats.Value, IsCredit = true }, null)
                : (null, "Error: 'amountSats' is required for BitcoinIncome."),
            "FIATTOFIATTRANSFER" => !string.IsNullOrWhiteSpace(toAccountId) && fromAmount.HasValue && toAmount.HasValue
                ? (new FiatToFiatTransferDto { FromAccountId = fromAccountId, ToAccountId = toAccountId, FromAmount = fromAmount.Value, ToAmount = toAmount.Value }, null)
                : (null, "Error: 'toAccountId', 'fromAmount', and 'toAmount' are required for FiatToFiatTransfer."),
            "BITCOINTOBITCOINTRANSFER" => !string.IsNullOrWhiteSpace(toAccountId) && amountSats.HasValue
                ? (new BitcoinToBitcoinTransferDto { FromAccountId = fromAccountId, ToAccountId = toAccountId, AmountSats = amountSats.Value }, null)
                : (null, "Error: 'toAccountId' and 'amountSats' are required for BitcoinToBitcoinTransfer."),
            "FIATTOBITCOINTRANSFER" => !string.IsNullOrWhiteSpace(toAccountId) && fromFiatAmount.HasValue && toSatsAmount.HasValue
                ? (new FiatToBitcoinTransferDto { FromAccountId = fromAccountId, ToAccountId = toAccountId, FromFiatAmount = fromFiatAmount.Value, ToSatsAmount = toSatsAmount.Value }, null)
                : (null, "Error: 'toAccountId', 'fromFiatAmount', and 'toSatsAmount' are required for FiatToBitcoinTransfer."),
            "BITCOINTOFIATTRANSFER" => !string.IsNullOrWhiteSpace(toAccountId) && fromSatsAmount.HasValue && toFiatAmount.HasValue
                ? (new BitcoinToFiatTransferDto { FromAccountId = fromAccountId, ToAccountId = toAccountId, FromSatsAmount = fromSatsAmount.Value, ToFiatAmount = toFiatAmount.Value }, null)
                : (null, "Error: 'toAccountId', 'fromSatsAmount', and 'toFiatAmount' are required for BitcoinToFiatTransfer."),
            _ => (null, $"Error: Unknown transactionType '{transactionType}'.")
        };
    }

    private static DateOnly? ParseDate(string? dateString)
    {
        if (string.IsNullOrWhiteSpace(dateString))
            return null;

        return DateOnly.Parse(dateString);
    }

    private static string[]? ParseIds(string? ids)
    {
        if (string.IsNullOrWhiteSpace(ids))
            return null;

        return ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}
