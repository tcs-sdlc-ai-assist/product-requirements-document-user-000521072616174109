using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace backend.Models;

public enum AuditStatus
{
    Success,
    Failure
}

public enum AuditAction
{
    LOGIN,
    LOGOUT,
    TOKEN_REFRESH,
    USER_CREATED,
    USER_READ,
    USER_UPDATED,
    USER_SOFT_DELETED,
    PROFILE_READ,
    PROFILE_UPDATED,
    PASSWORD_CHANGED,
    AUDIT_LOG_READ
}

public class AuditEvent
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    [BsonRepresentation(BsonType.ObjectId)]
    [BsonIgnoreIfNull]
    public string? UserId { get; set; }

    [BsonRepresentation(BsonType.ObjectId)]
    [BsonIgnoreIfNull]
    public string? ActorUserId { get; set; }

    [BsonRepresentation(BsonType.ObjectId)]
    [BsonIgnoreIfNull]
    public string? TargetUserId { get; set; }

    [BsonRepresentation(BsonType.String)]
    public AuditAction Action { get; set; }

    [BsonRepresentation(BsonType.String)]
    public AuditStatus Status { get; set; }

    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime Timestamp { get; set; }

    [BsonIgnoreIfNull]
    public string? CorrelationId { get; set; }
}
