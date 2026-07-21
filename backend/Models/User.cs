using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace backend.Models;

public class User
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    public string Username { get; set; } = string.Empty;

    public string Address { get; set; } = string.Empty;

    public string City { get; set; } = string.Empty;

    public string Country { get; set; } = string.Empty;

    public string EncryptedAadhaarNumber { get; set; } = string.Empty;

    public string AadhaarBlindIndex { get; set; } = string.Empty;

    public string EncryptedPanNumber { get; set; } = string.Empty;

    public string PanBlindIndex { get; set; } = string.Empty;

    public string Education { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    [BsonRepresentation(BsonType.String)]
    public Role Role { get; set; } = Role.User;

    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime CreatedAt { get; set; }

    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime UpdatedAt { get; set; }

    public int Version { get; set; } = 1;

    [BsonIgnore]
    public string ETag => $"\"{Version}\"";

    public string PasswordHash { get; set; } = string.Empty;

    public List<RefreshSession> RefreshSessions { get; set; } = [];
}

public class RefreshSession
{
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = ObjectId.GenerateNewId().ToString();

    public string TokenHash { get; set; } = string.Empty;

    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime ExpiresAt { get; set; }

    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime CreatedAt { get; set; }

    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    [BsonIgnoreIfNull]
    public DateTime? RevokedAt { get; set; }
}
