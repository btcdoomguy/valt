using Valt.App.Modules.Alerts.DTOs;

namespace Valt.App.Modules.Alerts.Contracts;

public interface IAlertAcknowledgementRepository
{
    Task<AlertAcknowledgementDTO?> GetByKeyAsync(string alertKey);
    Task UpsertAsync(AlertAcknowledgementDTO acknowledgement);
    Task ClearDismissedAsync();
}
