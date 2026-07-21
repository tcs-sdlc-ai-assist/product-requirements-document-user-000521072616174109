using MongoDB.Driver;
using backend.Models;

namespace backend.Data;

public static class MongoIndexes
{
    public static async Task CreateAsync(MongoDbContext context, CancellationToken cancellationToken = default)
    {
        var users = context.Users.Indexes;
        await users.CreateManyAsync([
            new CreateIndexModel<User>(Builders<User>.IndexKeys.Ascending(x => x.Username), new CreateIndexOptions { Unique = true, Name = "ux_users_username" }),
            new CreateIndexModel<User>(Builders<User>.IndexKeys.Ascending(x => x.AadhaarBlindIndex), new CreateIndexOptions { Name = "ix_users_aadhaar_blind" }),
            new CreateIndexModel<User>(Builders<User>.IndexKeys.Ascending(x => x.PanBlindIndex), new CreateIndexOptions { Name = "ix_users_pan_blind" }),
            new CreateIndexModel<User>(Builders<User>.IndexKeys.Ascending(x => x.IsActive).Ascending(x => x.Username).Ascending(x => x.Id), new CreateIndexOptions { Name = "ix_users_list" }),
            new CreateIndexModel<User>(Builders<User>.IndexKeys.Ascending(x => x.IsActive).Ascending(x => x.Country).Ascending(x => x.Education).Ascending(x => x.Username).Ascending(x => x.Id), new CreateIndexOptions { Name = "ix_users_status_country_education_username" }),
            new CreateIndexModel<User>(Builders<User>.IndexKeys.Ascending(x => x.IsActive).Ascending(x => x.City).Ascending(x => x.Id), new CreateIndexOptions { Name = "ix_users_status_city" })
        ], cancellationToken: cancellationToken);

        var audit = context.AuditEvents.Indexes;
        await audit.CreateManyAsync([
            new CreateIndexModel<AuditEvent>(Builders<AuditEvent>.IndexKeys.Descending(x => x.Timestamp).Descending(x => x.Id), new CreateIndexOptions { Name = "ix_audit_timestamp" }),
            new CreateIndexModel<AuditEvent>(Builders<AuditEvent>.IndexKeys.Ascending(x => x.UserId).Descending(x => x.Timestamp).Descending(x => x.Id), new CreateIndexOptions { Name = "ix_audit_user_timestamp" }),
            new CreateIndexModel<AuditEvent>(Builders<AuditEvent>.IndexKeys.Ascending(x => x.Action).Ascending(x => x.Status).Descending(x => x.Timestamp), new CreateIndexOptions { Name = "ix_audit_action_status_timestamp" })
        ], cancellationToken: cancellationToken);
    }
}
