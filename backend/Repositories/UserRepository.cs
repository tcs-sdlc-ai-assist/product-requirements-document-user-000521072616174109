using MongoDB.Bson;
using MongoDB.Driver;
using backend.Data;
using backend.Dtos;
using backend.Models;

namespace backend.Repositories;

public sealed class UserRepository(MongoDbContext context) : IUserRepository
{
    private readonly IMongoCollection<User> _users = context.Users;

    public async Task<User?> GetByIdAsync(string id, bool includeInactive, CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(id, out _)) return null;
        var filter = Builders<User>.Filter.Eq(x => x.Id, id);
        if (!includeInactive) filter &= Builders<User>.Filter.Eq(x => x.IsActive, true);
        return await _users.Find(filter).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken = default) =>
        await _users.Find(x => x.Username == NormalizeUsername(username)).FirstOrDefaultAsync(cancellationToken);

    public async Task<PagedResult<User>> SearchAsync(UserSearchQuery query, string? aadhaarBlindIndex, string? panBlindIndex, CancellationToken cancellationToken = default)
    {
        ValidatePage(query.Page, query.PageSize);
        var filter = BuildSearchFilter(query, aadhaarBlindIndex, panBlindIndex);
        var total = await _users.CountDocumentsAsync(filter, cancellationToken: cancellationToken);
        var sort = BuildSort(query.SortBy, query.SortOrder);
        var items = await _users.Find(filter)
            .Project(ListProjection)
            .Sort(sort)
            .Skip((query.Page - 1) * query.PageSize)
            .Limit(query.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<User>(items, total, query.Page, query.PageSize, TotalPages(total, query.PageSize));
    }

    public Task CreateAsync(User user, CancellationToken cancellationToken = default) => _users.InsertOneAsync(user, cancellationToken: cancellationToken);

    public async Task<bool> ReplaceIfVersionAsync(User user, int expectedVersion, CancellationToken cancellationToken = default)
    {
        var filter = Builders<User>.Filter.Eq(x => x.Id, user.Id) & Builders<User>.Filter.Eq(x => x.Version, expectedVersion);
        var result = await _users.ReplaceOneAsync(filter, user, cancellationToken: cancellationToken);
        return result.ModifiedCount == 1;
    }

    public async Task<bool> SoftDeleteIfVersionAsync(string id, int expectedVersion, DateTime updatedAt, CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(id, out _)) return false;
        var filter = Builders<User>.Filter.Eq(x => x.Id, id) & Builders<User>.Filter.Eq(x => x.Version, expectedVersion) & Builders<User>.Filter.Eq(x => x.IsActive, true);
        var update = Builders<User>.Update.Set(x => x.IsActive, false).Set(x => x.UpdatedAt, updatedAt).Inc(x => x.Version, 1);
        var result = await _users.UpdateOneAsync(filter, update, cancellationToken: cancellationToken);
        return result.ModifiedCount == 1;
    }

    public async Task<User?> FindByRefreshTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default) =>
        await _users.Find(Builders<User>.Filter.ElemMatch(x => x.RefreshSessions, x => x.TokenHash == tokenHash && x.RevokedAt == null && x.ExpiresAt > DateTime.UtcNow)).FirstOrDefaultAsync(cancellationToken);

    public async Task<bool> RotateRefreshSessionAsync(string userId, string oldTokenHash, RefreshSession replacement, CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(userId, out _)) return false;
        var current = await FindByRefreshTokenHashAsync(oldTokenHash, cancellationToken);
        if (current?.Id != userId) return false;
        var sessions = current.RefreshSessions;
        var old = sessions.FirstOrDefault(x => x.TokenHash == oldTokenHash && x.RevokedAt is null && x.ExpiresAt > DateTime.UtcNow);
        if (old is null) return false;
        old.RevokedAt = DateTime.UtcNow;
        sessions.Add(replacement);
        var update = Builders<User>.Update.Set(x => x.RefreshSessions, sessions);
        var filter = Builders<User>.Filter.Eq(x => x.Id, userId) & Builders<User>.Filter.ElemMatch(x => x.RefreshSessions, x => x.TokenHash == oldTokenHash && x.RevokedAt == null);
        var result = await _users.UpdateOneAsync(filter, update, cancellationToken: cancellationToken);
        return result.ModifiedCount == 1;
    }

    public async Task RevokeRefreshSessionAsync(string tokenHash, DateTime revokedAt, CancellationToken cancellationToken = default)
    {
        await _users.UpdateOneAsync(Builders<User>.Filter.ElemMatch(x => x.RefreshSessions, x => x.TokenHash == tokenHash && x.RevokedAt == null), Builders<User>.Update.Set("RefreshSessions.$.RevokedAt", revokedAt), cancellationToken: cancellationToken);
    }

    public async Task RevokeAllRefreshSessionsAsync(string userId, DateTime revokedAt, CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(userId, out _)) return;
        var filter = Builders<User>.Filter.Eq(x => x.Id, userId);
        var update = Builders<User>.Update.Set("RefreshSessions.$[].RevokedAt", revokedAt);
        await _users.UpdateOneAsync(filter, update, cancellationToken: cancellationToken);
    }

    private static readonly ProjectionDefinition<User, User> ListProjection = Builders<User>.Projection.Expression(user => new User
    {
        Id = user.Id,
        Username = user.Username,
        City = user.City,
        Country = user.Country,
        Education = user.Education,
        IsActive = user.IsActive,
        CreatedAt = user.CreatedAt,
        UpdatedAt = user.UpdatedAt,
        Version = user.Version
    });

    private static FilterDefinition<User> BuildSearchFilter(UserSearchQuery query, string? aadhaarBlindIndex, string? panBlindIndex)
    {
        var filters = new List<FilterDefinition<User>>();
        if (query.Status != UserStatus.all) filters.Add(Builders<User>.Filter.Eq(x => x.IsActive, query.Status == UserStatus.active));
        if (!string.IsNullOrWhiteSpace(query.Country)) filters.Add(Builders<User>.Filter.Eq(x => x.Country, query.Country.Trim().ToUpperInvariant()));
        if (!string.IsNullOrWhiteSpace(query.Education)) filters.Add(Builders<User>.Filter.Eq(x => x.Education, query.Education.Trim()));
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            var escaped = System.Text.RegularExpressions.Regex.Escape(search);
            var prefix = new BsonRegularExpression($"^{escaped}", "i");
            var matches = new List<FilterDefinition<User>> { Builders<User>.Filter.Regex(x => x.Username, prefix), Builders<User>.Filter.Regex(x => x.City, prefix) };
            if (!string.IsNullOrEmpty(aadhaarBlindIndex)) matches.Add(Builders<User>.Filter.Eq(x => x.AadhaarBlindIndex, aadhaarBlindIndex));
            if (!string.IsNullOrEmpty(panBlindIndex)) matches.Add(Builders<User>.Filter.Eq(x => x.PanBlindIndex, panBlindIndex));
            filters.Add(Builders<User>.Filter.Or(matches));
        }
        return filters.Count == 0 ? Builders<User>.Filter.Empty : Builders<User>.Filter.And(filters);
    }

    private static SortDefinition<User> BuildSort(string sortBy, string sortOrder)
    {
        var field = sortBy.Trim().ToLowerInvariant() switch { "username" => "Username", "city" => "City", "country" => "Country", "education" => "Education", "createdat" => "CreatedAt", _ => throw new ArgumentOutOfRangeException(nameof(sortBy), "Unsupported sort field.") };
        var descending = sortOrder.Equals("desc", StringComparison.OrdinalIgnoreCase) ? true : sortOrder.Equals("asc", StringComparison.OrdinalIgnoreCase) ? false : throw new ArgumentOutOfRangeException(nameof(sortOrder), "Unsupported sort order.");
        var keys = Builders<User>.Sort;
        return descending ? keys.Descending(field).Descending(x => x.Id) : keys.Ascending(field).Ascending(x => x.Id);
    }

    private static string NormalizeUsername(string username) => username.Trim().ToLowerInvariant();
    private static void ValidatePage(int page, int pageSize) { if (page < 1 || pageSize is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(pageSize), "Page must be positive and page size must be 1 through 100."); }
    private static int TotalPages(long total, int pageSize) => total == 0 ? 0 : checked((int)Math.Ceiling(total / (double)pageSize));
}
