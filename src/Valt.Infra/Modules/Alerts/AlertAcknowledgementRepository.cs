using LiteDB;
using Valt.App.Modules.Alerts.Contracts;
using Valt.App.Modules.Alerts.DTOs;
using Valt.Infra.DataAccess;

namespace Valt.Infra.Modules.Alerts;

internal sealed class AlertAcknowledgementRepository : IAlertAcknowledgementRepository
{
    private readonly ILocalDatabase _localDatabase;

    public AlertAcknowledgementRepository(ILocalDatabase localDatabase)
    {
        _localDatabase = localDatabase;
    }

    public Task<AlertAcknowledgementDTO?> GetByKeyAsync(string alertKey)
    {
        if (!_localDatabase.HasDatabaseOpen)
            return Task.FromResult<AlertAcknowledgementDTO?>(null);

        var entity = _localDatabase.GetAlertAcknowledgements().FindOne(x => x.AlertKey == alertKey);
        return Task.FromResult(entity is null ? null : MapToDto(entity));
    }

    public Task UpsertAsync(AlertAcknowledgementDTO acknowledgement)
    {
        if (!_localDatabase.HasDatabaseOpen)
            return Task.CompletedTask;

        var collection = _localDatabase.GetAlertAcknowledgements();
        var existing = collection.FindOne(x => x.AlertKey == acknowledgement.AlertKey);

        if (existing is not null)
        {
            existing.Fingerprint = acknowledgement.Fingerprint;
            existing.SnoozedUntilUtc = acknowledgement.SnoozedUntilUtc;
            existing.IsDismissed = acknowledgement.IsDismissed;
            existing.UpdatedAtUtc = acknowledgement.UpdatedAtUtc;
            collection.Update(existing);
        }
        else
        {
            collection.Insert(new AlertAcknowledgementEntity
            {
                Id = ObjectId.NewObjectId(),
                AlertKey = acknowledgement.AlertKey,
                Fingerprint = acknowledgement.Fingerprint,
                SnoozedUntilUtc = acknowledgement.SnoozedUntilUtc,
                IsDismissed = acknowledgement.IsDismissed,
                UpdatedAtUtc = acknowledgement.UpdatedAtUtc
            });
        }

        return Task.CompletedTask;
    }

    public Task ClearDismissedAsync()
    {
        if (!_localDatabase.HasDatabaseOpen)
            return Task.CompletedTask;

        _localDatabase.GetAlertAcknowledgements().DeleteMany(x => x.IsDismissed);
        return Task.CompletedTask;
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
