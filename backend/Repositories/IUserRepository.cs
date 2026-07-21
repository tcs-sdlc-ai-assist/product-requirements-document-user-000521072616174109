using backend.Dtos;
using backend.Models;

namespace backend.Repositories;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(string id, bool includeInactive, CancellationToken cancellationToken = default);
    Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken = default);
    Task<PagedResult<User>> SearchAsync(UserSearchQuery query, string? aadhaarBlindIndex, string? panBlindIndex, CancellationToken cancellationToken = default);
    Task CreateAsync(User user, CancellationToken cancellationToken = default);
    Task<bool> ReplaceIfVersionAsync(User user, int expectedVersion, CancellationToken cancellationToken = default);
    Task<bool> SoftDeleteIfVersionAsync(string id, int expectedVersion, DateTime updatedAt, CancellationToken cancellationToken = default);
    Task<User?> FindByRefreshTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default);
    Task<bool> RotateRefreshSessionAsync(string userId, string oldTokenHash, RefreshSession replacement, CancellationToken cancellationToken = default);
    Task RevokeRefreshSessionAsync(string tokenHash, DateTime revokedAt, CancellationToken cancellationToken = default);
    Task RevokeAllRefreshSessionsAsync(string userId, DateTime revokedAt, CancellationToken cancellationToken = default);
}
