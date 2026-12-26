using LiteDB;

namespace Valt.Infra.Modules.Alerts;

public sealed class AlertAcknowledgementEntity
{
    [BsonId] public ObjectId Id { get; set; } = null!;
    [BsonField("key")] public string AlertKey { get; set; } = string.Empty;
    [BsonField("fp")] public string Fingerprint { get; set; } = string.Empty;
    [BsonField("snooze")] public DateTime? SnoozedUntilUtc { get; set; }
    [BsonField("dismiss")] public bool IsDismissed { get; set; }
    [BsonField("upd")] public DateTime UpdatedAtUtc { get; set; }
}
