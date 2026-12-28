using System.ComponentModel;
using ModelContextProtocol.Server;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Notifications;
using Valt.App.Kernel.Queries;
using Valt.App.Modules.Alerts.Commands.DismissAlert;
using Valt.App.Modules.Alerts.Commands.ResetDismissedAlerts;
using Valt.App.Modules.Alerts.Commands.SnoozeAlert;
using Valt.App.Modules.Alerts.DTOs;
using Valt.App.Modules.Alerts.Queries.GetActiveAlerts;
using Valt.Infra.Mcp.Notifications;

namespace Valt.Infra.Mcp.Tools;

/// <summary>
/// MCP tools for financial alerts inspection and acknowledgement.
/// </summary>
[McpServerToolType]
public class AlertTools
{
    /// <summary>
    /// Gets active financial alerts across loans, leveraged positions, liquidity pools, fixed expenses, and goals.
    /// </summary>
    [McpServerTool, Description("Get active financial alerts across loans, leveraged positions, liquidity pools, fixed expenses, and goals")]
    public static async Task<IReadOnlyList<AlertDTO>> GetAlerts(
        IQueryDispatcher dispatcher,
        [Description("Whether to include snoozed alerts in the result")] bool includeSnoozed = false,
        [Description("Whether to include dismissed alerts in the result")] bool includeDismissed = false)
    {
        return await dispatcher.DispatchAsync(new GetActiveAlertsQuery(includeSnoozed, includeDismissed));
    }

    /// <summary>
    /// Snoozes an active alert for a specified number of hours.
    /// </summary>
    [McpServerTool, Description("Snooze an alert by its alertKey for a number of hours (default: 24)")]
    public static async Task<string> SnoozeAlert(
        ICommandDispatcher commandDispatcher,
        IQueryDispatcher queryDispatcher,
        INotificationPublisher publisher,
        [Description("The unique alertKey of the alert to snooze (from GetAlerts)")] string alertKey,
        [Description("Number of hours to snooze the alert (must be > 0, default: 24)")] int hours = 24)
    {
        var alerts = await queryDispatcher.DispatchAsync(new GetActiveAlertsQuery(IncludeSnoozed: true, IncludeDismissed: true));
        var alert = alerts.FirstOrDefault(a => string.Equals(a.AlertKey, alertKey, StringComparison.Ordinal));
        if (alert is null)
            return $"Error: Alert '{alertKey}' not found";

        var result = await commandDispatcher.DispatchAsync(new SnoozeAlertCommand
        {
            AlertKey = alert.AlertKey,
            Fingerprint = alert.Fingerprint,
            Hours = hours
        });

        if (result.IsFailure)
            return $"Error: {result.Error?.Message ?? "Unknown error"}";

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Alert '{alertKey}' snoozed for {hours} hour(s)";
    }

    /// <summary>
    /// Dismisses an alert for its current condition fingerprint.
    /// </summary>
    [McpServerTool, Description("Dismiss an alert by its alertKey for its current condition")]
    public static async Task<string> DismissAlert(
        ICommandDispatcher commandDispatcher,
        IQueryDispatcher queryDispatcher,
        INotificationPublisher publisher,
        [Description("The unique alertKey of the alert to dismiss (from GetAlerts)")] string alertKey)
    {
        var alerts = await queryDispatcher.DispatchAsync(new GetActiveAlertsQuery(IncludeSnoozed: true, IncludeDismissed: true));
        var alert = alerts.FirstOrDefault(a => string.Equals(a.AlertKey, alertKey, StringComparison.Ordinal));
        if (alert is null)
            return $"Error: Alert '{alertKey}' not found";

        var result = await commandDispatcher.DispatchAsync(new DismissAlertCommand
        {
            AlertKey = alert.AlertKey,
            Fingerprint = alert.Fingerprint
        });

        if (result.IsFailure)
            return $"Error: {result.Error?.Message ?? "Unknown error"}";

        await publisher.PublishAsync(new McpDataChangedNotification());
        return $"Alert '{alertKey}' dismissed";
    }

    /// <summary>
    /// Clears all dismissed alert acknowledgements so previously dismissed alerts can resurface.
    /// </summary>
    [McpServerTool, Description("Clear all dismissed alert acknowledgements so previously dismissed alerts can resurface")]
    public static async Task<string> ResetDismissedAlerts(
        ICommandDispatcher commandDispatcher,
        INotificationPublisher publisher)
    {
        var result = await commandDispatcher.DispatchAsync(new ResetDismissedAlertsCommand());

        if (result.IsFailure)
            return $"Error: {result.Error?.Message ?? "Unknown error"}";

        await publisher.PublishAsync(new McpDataChangedNotification());
        return "All dismissed alerts reset";
    }
}
