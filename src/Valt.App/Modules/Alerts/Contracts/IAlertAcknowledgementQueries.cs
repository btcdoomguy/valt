using Valt.App.Modules.Alerts.DTOs;

namespace Valt.App.Modules.Alerts.Contracts;

public interface IAlertAcknowledgementQueries
{
    Task<IReadOnlyList<AlertAcknowledgementDTO>> GetAllAsync();
    Task<AlertAcknowledgementDTO?> GetByKeyAsync(string alertKey);
}
