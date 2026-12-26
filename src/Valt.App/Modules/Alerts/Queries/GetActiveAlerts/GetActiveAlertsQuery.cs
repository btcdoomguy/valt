using Valt.App.Kernel.Queries;
using Valt.App.Modules.Alerts.DTOs;

namespace Valt.App.Modules.Alerts.Queries.GetActiveAlerts;

public sealed record GetActiveAlertsQuery(bool IncludeSnoozed = false, bool IncludeDismissed = false)
    : IQuery<IReadOnlyList<AlertDTO>>;
