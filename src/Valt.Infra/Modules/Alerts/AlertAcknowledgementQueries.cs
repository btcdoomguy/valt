using Valt.App.Modules.Alerts.Contracts;
using Valt.App.Modules.Alerts.DTOs;
using Valt.Infra.DataAccess;

namespace Valt.Infra.Modules.Alerts;

internal sealed class AlertAcknowledgementQueries : IAlertAcknowledgementQueries
{
    private readonly ILocalDatabase _localDatabase;

    public AlertAcknowledgementQueries(ILocalDatabase localDatabase)
    {
        _localDatabase = localDatabase;
    }

    public Task<IReadOnlyList<AlertAcknowledgementDTO>> GetAllAsync()
    {
        if (!_localDatabase.HasDatabaseOpen)
            return Task.FromResult<IReadOnlyList<AlertAcknowledgementDTO>>([]);

        var entities = _localDatabase.GetAlertAcknowledgements()
            .FindAll()
            .Select(MapToDto)
            .ToList();

        return Task.FromResult<IReadOnlyList<AlertAcknowledgementDTO>>(entities);
    }

    public Task<AlertAcknowledgementDTO?> GetByKeyAsync(string alertKey)
    {
        if (!_localDatabase.HasDatabaseOpen)
            return Task.FromResult<AlertAcknowledgementDTO?>(null);

        var entity = _localDatabase.GetAlertAcknowledgements().FindOne(x => x.AlertKey == alertKey);
        return Task.FromResult(entity is null ? null : MapToDto(entity));
    }

    private static AlertAcknowledgementDTO MapToDto(AlertAcknowledgementEntity entity) => new()
    {
        AlertKey = entity.AlertKey,
        Fingerprint = entity.Fingerprint,
        SnoozedUntilUtc = entity.SnoozedUntilUtc,
        IsDismissed = entity.IsDismissed,
        UpdatedAtUtc = entity.UpdatedAtUtc
    };
}
