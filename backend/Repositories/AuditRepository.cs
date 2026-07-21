using MongoDB.Bson;
using MongoDB.Driver;
using backend.Data;
using backend.Dtos;
using backend.Models;

namespace backend.Repositories;

public sealed class AuditRepository(MongoDbContext context) : IAuditRepository
{
    private readonly IMongoCollection<AuditEvent> _auditEvents = context.AuditEvents;

    public Task CreateAsync(AuditEvent auditEvent, CancellationToken cancellationToken = default) => _auditEvents.InsertOneAsync(auditEvent, cancellationToken: cancellationToken);

    public async Task<PagedResult<AuditEvent>> SearchAsync(AuditLogQuery query, CancellationToken cancellationToken = default)
    {
        if (query.Page < 1 || query.PageSize is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(query), "Page must be positive and page size must be 1 through 100.");
        if (query.From is not null && query.To is not null && query.From > query.To) throw new ArgumentOutOfRangeException(nameof(query), "From must not be later than To.");
        if (query.UserId is not null && !ObjectId.TryParse(query.UserId, out _)) throw new ArgumentOutOfRangeException(nameof(query.UserId), "User ID must be an ObjectId.");
        var filters = new List<FilterDefinition<AuditEvent>>();
        if (query.Action is not null) filters.Add(Builders<AuditEvent>.Filter.Eq(x => x.Action, query.Action));
        if (query.Status is not null) filters.Add(Builders<AuditEvent>.Filter.Eq(x => x.Status, query.Status));
        if (query.UserId is not null) filters.Add(Builders<AuditEvent>.Filter.Eq(x => x.UserId, query.UserId));
        if (query.From is not null) filters.Add(Builders<AuditEvent>.Filter.Gte(x => x.Timestamp, DateTime.SpecifyKind(query.From.Value, DateTimeKind.Utc)));
        if (query.To is not null) filters.Add(Builders<AuditEvent>.Filter.Lte(x => x.Timestamp, DateTime.SpecifyKind(query.To.Value, DateTimeKind.Utc)));
        var filter = filters.Count == 0 ? Builders<AuditEvent>.Filter.Empty : Builders<AuditEvent>.Filter.And(filters);
        var descending = query.SortOrder.Equals("desc", StringComparison.OrdinalIgnoreCase) ? true : query.SortOrder.Equals("asc", StringComparison.OrdinalIgnoreCase) ? false : throw new ArgumentOutOfRangeException(nameof(query.SortOrder), "Sort order must be asc or desc.");
        var sort = descending ? Builders<AuditEvent>.Sort.Descending(x => x.Timestamp).Descending(x => x.Id) : Builders<AuditEvent>.Sort.Ascending(x => x.Timestamp).Ascending(x => x.Id);
        var total = await _auditEvents.CountDocumentsAsync(filter, cancellationToken: cancellationToken);
        var items = await _auditEvents.Find(filter).Sort(sort).Skip((query.Page - 1) * query.PageSize).Limit(query.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<AuditEvent>(items, total, query.Page, query.PageSize, total == 0 ? 0 : checked((int)Math.Ceiling(total / (double)query.PageSize)));
    }
}