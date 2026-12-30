using System.ComponentModel;
using System.Globalization;
using ModelContextProtocol.Server;
using Valt.App.Kernel;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Notifications;
using Valt.App.Kernel.Queries;
using Valt.App.Modules.Budget.FixedExpenses.Commands.CreateFixedExpense;
using Valt.App.Modules.Budget.FixedExpenses.Commands.DeleteFixedExpense;
using Valt.App.Modules.Budget.FixedExpenses.Commands.EditFixedExpense;
using Valt.App.Modules.Budget.FixedExpenses.Commands.IgnoreFixedExpense;
using Valt.App.Modules.Budget.FixedExpenses.Commands.MarkFixedExpenseAsPaid;
using Valt.App.Modules.Budget.FixedExpenses.Commands.UndoIgnoreFixedExpense;
using Valt.App.Modules.Budget.FixedExpenses.Commands.UnmarkFixedExpenseAsPaid;
using Valt.App.Modules.Budget.FixedExpenses.DTOs;
using Valt.App.Modules.Budget.FixedExpenses.Queries.GetFixedExpense;
using Valt.App.Modules.Budget.FixedExpenses.Queries.GetFixedExpenseHistory;
using Valt.App.Modules.Budget.FixedExpenses.Queries.GetFixedExpenseNames;
using Valt.App.Modules.Budget.FixedExpenses.Queries.GetFixedExpenses;
using Valt.App.Modules.Budget.FixedExpenses.Queries.GetFixedExpensesOfMonth;
using Valt.Infra.Mcp.Notifications;

namespace Valt.Infra.Mcp.Tools.Budget;

/// <summary>
/// MCP tools for fixed expense management.
/// </summary>
[McpServerToolType]
public class FixedExpenseTools
{
    /// <summary>
    /// Gets all fixed expenses.
    /// </summary>
    [McpServerTool, Description("Get all fixed/recurring expenses")]
    public static async Task<IReadOnlyList<FixedExpenseDTO>> GetFixedExpenses(
        IQueryDispatcher dispatcher)
    {
        return await dispatcher.DispatchAsync(new GetFixedExpensesQuery());
    }

    /// <summary>
    /// Gets a single fixed expense by ID.
    /// </summary>
    [McpServerTool, Description("Get a single fixed expense by its ID")]
    public static async Task<FixedExpenseDTO?> GetFixedExpense(
        IQueryDispatcher dispatcher,
        [Description("The fixed expense ID")] string fixedExpenseId)
    {
        return await dispatcher.DispatchAsync(new GetFixedExpenseQuery { FixedExpenseId = fixedExpenseId });
    }

    /// <summary>
    /// Creates a new fixed expense with a fixed amount (monthly).
    /// </summary>
    [McpServerTool, Description("Create a new monthly fixed expense with a constant amount")]
    public static async Task<string> CreateMonthlyFixedExpense(
        ICommandDispatcher dispatcher,
        INotificationPublisher publisher,
        [Description("Expense name")] string name,
        [Description("Category ID")] string categoryId,
        [Description("Fixed amount value")] decimal amount,
        [Description("Day of month (1-28) when the expense is due")] int dayOfMonth,
        [Description("Start period date (format: yyyy-MM-dd)")] string startPeriod,
        [Description("Default account ID (optional)")] string? defaultAccountId = null,
        [Description("Currency code if not using account currency (optional, e.g., USD)")] string? currency = null,
        [Description("Whether the expense is enabled")] bool enabled = true)
    {
        var result = await dispatcher.DispatchAsync(new CreateFixedExpenseCommand
        {
            Name = name,
            CategoryId = categoryId,
            DefaultAccountId = defaultAccountId,
            Currency = currency,
            Enabled = enabled,
            Ranges =
            [
                new FixedExpenseRangeInputDTO
                {
                    PeriodStart = DateOnly.Parse(startPeriod),
                    FixedAmount = amount,
                    PeriodId = 0, // Monthly
                    Day = dayOfMonth
                }
            ]
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error?.Message ?? "Unknown error"}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Fixed expense created with ID: {result.Value.FixedExpenseId}";
    }

    /// <summary>
    /// Creates a new fixed expense with a variable amount range (monthly).
    /// </summary>
    [McpServerTool, Description("Create a new monthly fixed expense with a variable amount range")]
    public static async Task<string> CreateMonthlyVariableExpense(
        ICommandDispatcher dispatcher,
        INotificationPublisher publisher,
        [Description("Expense name")] string name,
        [Description("Category ID")] string categoryId,
        [Description("Minimum expected amount")] decimal minAmount,
        [Description("Maximum expected amount")] decimal maxAmount,
        [Description("Day of month (1-28) when the expense is due")] int dayOfMonth,
        [Description("Start period date (format: yyyy-MM-dd)")] string startPeriod,
        [Description("Default account ID (optional)")] string? defaultAccountId = null,
        [Description("Currency code if not using account currency (optional, e.g., USD)")] string? currency = null,
        [Description("Whether the expense is enabled")] bool enabled = true)
    {
        var result = await dispatcher.DispatchAsync(new CreateFixedExpenseCommand
        {
            Name = name,
            CategoryId = categoryId,
            DefaultAccountId = defaultAccountId,
            Currency = currency,
            Enabled = enabled,
            Ranges =
            [
                new FixedExpenseRangeInputDTO
                {
                    PeriodStart = DateOnly.Parse(startPeriod),
                    RangedAmountMin = minAmount,
                    RangedAmountMax = maxAmount,
                    PeriodId = 0, // Monthly
                    Day = dayOfMonth
                }
            ]
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error?.Message ?? "Unknown error"}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Fixed expense created with ID: {result.Value.FixedExpenseId}";
    }

    /// <summary>
    /// Edits an existing fixed expense's basic properties.
    /// </summary>
    [McpServerTool, Description("Edit an existing fixed expense's name, category, and enabled status")]
    public static async Task<string> EditFixedExpense(
        ICommandDispatcher dispatcher,
        INotificationPublisher publisher,
        [Description("The fixed expense ID to edit")] string fixedExpenseId,
        [Description("New expense name")] string name,
        [Description("New category ID")] string categoryId,
        [Description("Whether the expense is enabled")] bool enabled)
    {
        var result = await dispatcher.DispatchAsync(new EditFixedExpenseCommand
        {
            FixedExpenseId = fixedExpenseId,
            Name = name,
            CategoryId = categoryId,
            Enabled = enabled
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error?.Message ?? "Unknown error"}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Fixed expense {fixedExpenseId} updated successfully";
    }

    /// <summary>
    /// Deletes a fixed expense.
    /// </summary>
    [McpServerTool, Description("Delete a fixed expense (transactions will lose their association)")]
    public static async Task<string> DeleteFixedExpense(
        ICommandDispatcher dispatcher,
        INotificationPublisher publisher,
        [Description("The fixed expense ID to delete")] string fixedExpenseId)
    {
        var result = await dispatcher.DispatchAsync(new DeleteFixedExpenseCommand
        {
            FixedExpenseId = fixedExpenseId
        });

        if (result.IsFailure)
        {
            return $"Error: {result.Error?.Message ?? "Unknown error"}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Fixed expense {fixedExpenseId} deleted successfully";
    }

    /// <summary>
    /// Gets fixed expense occurrences for a specific month.
    /// </summary>
    [McpServerTool, Description("Get all fixed expense occurrences and payment states for a target month")]
    public static async Task<IReadOnlyList<FixedExpenseEntryDTO>> GetFixedExpensesOfMonth(
        IQueryDispatcher dispatcher,
        [Description("Target month (format: yyyy-MM or yyyy-MM-dd)")] string monthYear)
    {
        if (!TryParseMonthDate(monthYear, out var parsedMonth))
        {
            return [];
        }

        return await dispatcher.DispatchAsync(new GetFixedExpensesOfMonthQuery(parsedMonth));
    }

    /// <summary>
    /// Gets the transaction and price history of a fixed expense.
    /// </summary>
    [McpServerTool, Description("Get transaction and price history for a fixed expense")]
    public static async Task<FixedExpenseHistoryDTO?> GetFixedExpenseHistory(
        IQueryDispatcher dispatcher,
        [Description("The fixed expense ID")] string fixedExpenseId)
    {
        if (!IsValidObjectId(fixedExpenseId))
        {
            return null;
        }

        return await dispatcher.DispatchAsync(new GetFixedExpenseHistoryQuery { FixedExpenseId = fixedExpenseId });
    }

    /// <summary>
    /// Gets fixed expense names for autocomplete/selection.
    /// </summary>
    [McpServerTool, Description("Get enabled fixed expense names (optionally including a specific disabled fixed expense ID)")]
    public static async Task<FixedExpenseNamesDTO> GetFixedExpenseNames(
        IQueryDispatcher dispatcher,
        [Description("Optional current fixed expense ID to include even if disabled")] string? currentFixedExpenseId = null)
    {
        var validId = !string.IsNullOrWhiteSpace(currentFixedExpenseId) && IsValidObjectId(currentFixedExpenseId)
            ? currentFixedExpenseId
            : null;

        return await dispatcher.DispatchAsync(new GetFixedExpenseNamesQuery { CurrentFixedExpenseId = validId });
    }

    /// <summary>
    /// Marks a fixed expense occurrence as manually paid.
    /// </summary>
    [McpServerTool, Description("Mark a fixed expense occurrence as manually paid for a reference date")]
    public static Task<string> MarkFixedExpenseAsPaid(
        ICommandDispatcher dispatcher,
        IQueryDispatcher queryDispatcher,
        INotificationPublisher publisher,
        [Description("The fixed expense ID")] string fixedExpenseId,
        [Description("Reference date of the occurrence (format: yyyy-MM-dd)")] string referenceDate)
        => ExecuteFixedExpenseStateCommandAsync(
            dispatcher,
            queryDispatcher,
            publisher,
            fixedExpenseId,
            referenceDate,
            date => new MarkFixedExpenseAsPaidCommand(fixedExpenseId, date),
            "marked as paid");

    /// <summary>
    /// Unmarks a fixed expense occurrence that was marked as manually paid.
    /// </summary>
    [McpServerTool, Description("Unmark a manually paid fixed expense occurrence for a reference date")]
    public static Task<string> UnmarkFixedExpenseAsPaid(
        ICommandDispatcher dispatcher,
        IQueryDispatcher queryDispatcher,
        INotificationPublisher publisher,
        [Description("The fixed expense ID")] string fixedExpenseId,
        [Description("Reference date of the occurrence (format: yyyy-MM-dd)")] string referenceDate)
        => ExecuteFixedExpenseStateCommandAsync(
            dispatcher,
            queryDispatcher,
            publisher,
            fixedExpenseId,
            referenceDate,
            date => new UnmarkFixedExpenseAsPaidCommand(fixedExpenseId, date),
            "unmarked as paid");

    /// <summary>
    /// Ignores a fixed expense occurrence for a reference date.
    /// </summary>
    [McpServerTool, Description("Ignore a fixed expense occurrence for a reference date")]
    public static Task<string> IgnoreFixedExpense(
        ICommandDispatcher dispatcher,
        IQueryDispatcher queryDispatcher,
        INotificationPublisher publisher,
        [Description("The fixed expense ID")] string fixedExpenseId,
        [Description("Reference date of the occurrence (format: yyyy-MM-dd)")] string referenceDate)
        => ExecuteFixedExpenseStateCommandAsync(
            dispatcher,
            queryDispatcher,
            publisher,
            fixedExpenseId,
            referenceDate,
            date => new IgnoreFixedExpenseCommand(fixedExpenseId, date),
            "ignored");

    /// <summary>
    /// Undoes ignoring a fixed expense occurrence for a reference date.
    /// </summary>
    [McpServerTool, Description("Undo ignoring a fixed expense occurrence for a reference date")]
    public static Task<string> UndoIgnoreFixedExpense(
        ICommandDispatcher dispatcher,
        IQueryDispatcher queryDispatcher,
        INotificationPublisher publisher,
        [Description("The fixed expense ID")] string fixedExpenseId,
        [Description("Reference date of the occurrence (format: yyyy-MM-dd)")] string referenceDate)
        => ExecuteFixedExpenseStateCommandAsync(
            dispatcher,
            queryDispatcher,
            publisher,
            fixedExpenseId,
            referenceDate,
            date => new UndoIgnoreFixedExpenseCommand(fixedExpenseId, date),
            "un-ignored");

    private static async Task<string> ExecuteFixedExpenseStateCommandAsync(
        ICommandDispatcher dispatcher,
        IQueryDispatcher queryDispatcher,
        INotificationPublisher publisher,
        string fixedExpenseId,
        string referenceDate,
        Func<DateOnly, ICommand<Unit>> commandFactory,
        string successVerb)
    {
        if (!DateOnly.TryParseExact(referenceDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate)
            && !DateOnly.TryParse(referenceDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsedDate))
        {
            return "Error: Invalid referenceDate format (expected yyyy-MM-dd).";
        }

        if (string.IsNullOrWhiteSpace(fixedExpenseId) || !IsValidObjectId(fixedExpenseId))
        {
            return $"Error: Fixed expense '{fixedExpenseId}' not found.";
        }

        var existing = await queryDispatcher.DispatchAsync(new GetFixedExpenseQuery { FixedExpenseId = fixedExpenseId });
        if (existing is null)
        {
            return $"Error: Fixed expense '{fixedExpenseId}' not found.";
        }

        var result = await dispatcher.DispatchAsync(commandFactory(parsedDate));
        if (result.IsFailure)
        {
            return $"Error: {result.Error?.Message ?? "Unknown error"}";
        }

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Fixed expense '{fixedExpenseId}' {successVerb} for {parsedDate:yyyy-MM-dd}";
    }

    private static bool TryParseMonthDate(string? input, out DateOnly result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        if (DateOnly.TryParseExact(input, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out result))
        {
            return true;
        }

        if (DateOnly.TryParseExact(input, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out result))
        {
            return true;
        }

        return DateOnly.TryParse(input, CultureInfo.InvariantCulture, DateTimeStyles.None, out result);
    }

    private static bool IsValidObjectId(string? id)
        => !string.IsNullOrEmpty(id) && id.Length == 24 && id.All(Uri.IsHexDigit);
}
