using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using backend.Dtos;
using backend.Models;
using backend.Repositories;
using backend.Services;

namespace backend.tests;

public sealed class UserServiceTests
{
    [Fact]
    public async Task CreateAsync_NormalizesUsernameEncryptsSensitiveValuesAndAudits()
    {
        var repository = new FakeUserRepository();
        var audit = new FakeAuditService();
        var service = CreateService(repository, audit);
        var request = new CreateUserRequest("  New.User  ", "S0mething!Secure", "1 Main Street", "Pune", "in", "123456789012", "ABCDE1234Z", "Engineering");

        var result = await service.CreateAsync(Admin(), request);

        Assert.Equal("new.user", result.Body.Username);
        Assert.Equal("IN", result.Body.Country);
        Assert.Equal("********9012", result.Body.AadhaarNumber);
        Assert.Equal("******1234", result.Body.PanNumber);
        Assert.Single(repository.CreatedUsers);
        Assert.NotEqual(request.AadhaarNumber, repository.CreatedUsers[0].EncryptedAadhaarNumber);
        Assert.True(PasswordSecurity.Verify(request.Password, repository.CreatedUsers[0].PasswordHash));
        Assert.Contains(audit.Actions, action => action == AuditAction.USER_CREATED);
    }

    [Fact]
    public async Task UpdateAsync_WhenRepositoryRejectsVersion_ThrowsConcurrencyConflict()
    {
        var user = ExistingUser(version: 2);
        var repository = new FakeUserRepository { UserById = user, ReplaceResult = false };
        var service = CreateService(repository, new FakeAuditService());
        var request = new UpdateUserRequest("2 Main Street", "Mumbai", "IN", "123456789012", "ABCDE1234Z", "Science", true, null);

        var exception = await Assert.ThrowsAsync<ServiceException>(() => service.UpdateAsync(Admin(), user.Id, "\"2\"", request));

        Assert.Equal(409, exception.StatusCode);
        Assert.Equal("CONCURRENCY_CONFLICT", exception.Code);
    }

    [Fact]
    public async Task SearchAsync_ReturnsRepositoryPageAndBuildsSensitiveSearchIndex()
    {
        var user = ExistingUser();
        var repository = new FakeUserRepository
        {
            SearchResult = new PagedResult<User>([user], 7, 2, 3, 3)
        };
        var service = CreateService(repository, new FakeAuditService());
        var query = new UserSearchQuery(Page: 2, PageSize: 3, Search: "123456789012", SortBy: "username", SortOrder: "asc");

        var result = await service.SearchAsync(Admin(), query);

        Assert.Equal(7, result.Total);
        Assert.Equal(2, result.Page);
        Assert.Equal(3, result.PageSize);
        Assert.Single(result.Items);
        Assert.Equal(user.Id, result.Items[0].Id);
        Assert.NotNull(repository.LastAadhaarBlindIndex);
        Assert.Null(repository.LastPanBlindIndex);
    }

    [Fact]
    public async Task SearchAsync_RejectsPageSizesOutsideTheContract()
    {
        var service = CreateService(new FakeUserRepository(), new FakeAuditService());

        var exception = await Assert.ThrowsAsync<ServiceException>(() => service.SearchAsync(Admin(), new UserSearchQuery(PageSize: 101)));

        Assert.Equal(422, exception.StatusCode);
        Assert.Equal("VALIDATION_ERROR", exception.Code);
    }

    private static CallerContext Admin() => new("507f1f77bcf86cd799439010", Role.Admin, "test-correlation");

    private static UserService CreateService(FakeUserRepository repository, FakeAuditService audit) => new(
        repository,
        new FakeProtector(),
        new FakeTokenService(),
        audit,
        NullLogger<UserService>.Instance);

    private static User ExistingUser(int version = 1) => new()
    {
        Id = "507f1f77bcf86cd799439011",
        Username = "existing.user",
        Address = "1 Main Street",
        City = "Pune",
        Country = "IN",
        Education = "Engineering",
        EncryptedAadhaarNumber = "enc:123456789012",
        AadhaarBlindIndex = "index:123456789012",
        EncryptedPanNumber = "enc:ABCDE1234Z",
        PanBlindIndex = "index:ABCDE1234Z",
        PasswordHash = PasswordSecurity.Hash("S0mething!Secure"),
        Version = version,
        CreatedAt = DateTime.UtcNow.AddDays(-1),
        UpdatedAt = DateTime.UtcNow
    };

    private sealed class FakeProtector : IFieldProtector
    {
        public string Encrypt(string plaintext) => "enc:" + plaintext;
        public string Decrypt(string ciphertext) => ciphertext[4..];
        public string BlindIndex(string value) => "index:" + value.Trim().ToUpperInvariant();
        public string MaskAadhaar(string value) => "********" + value[^4..];
        public string MaskPan(string value) => "******" + value[^4..];
    }

    private sealed class FakeTokenService : ITokenService
    {
        public string CreateAccessToken(User user, out DateTime expiresAt) { expiresAt = DateTime.UtcNow.AddMinutes(15); return "access-token"; }
        public string CreateRefreshToken() => "refresh-token";
        public string HashRefreshToken(string refreshToken) => "hash:" + refreshToken;
    }

    private sealed class FakeAuditService : IAuditService
    {
        public List<AuditAction> Actions { get; } = [];
        public Task RecordAsync(AuditAction action, AuditStatus status, string? userId, string? actorUserId, string? targetUserId, string? correlationId, CancellationToken cancellationToken = default) { Actions.Add(action); return Task.CompletedTask; }
        public Task<PagedResult<AuditLogResponse>> SearchAsync(CallerContext caller, AuditLogQuery query, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class FakeUserRepository : IUserRepository
    {
        public List<User> CreatedUsers { get; } = [];
        public User? UserById { get; init; }
        public PagedResult<User> SearchResult { get; init; } = new([], 0, 1, 20, 0);
        public bool ReplaceResult { get; init; } = true;
        public string? LastAadhaarBlindIndex { get; private set; }
        public string? LastPanBlindIndex { get; private set; }
        public Task<User?> GetByIdAsync(string id, bool includeInactive, CancellationToken cancellationToken = default) => Task.FromResult(UserById);
        public Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken = default) => Task.FromResult<User?>(null);
        public Task<PagedResult<User>> SearchAsync(UserSearchQuery query, string? aadhaarBlindIndex, string? panBlindIndex, CancellationToken cancellationToken = default) { LastAadhaarBlindIndex = aadhaarBlindIndex; LastPanBlindIndex = panBlindIndex; return Task.FromResult(SearchResult); }
        public Task CreateAsync(User user, CancellationToken cancellationToken = default) { user.Id = "507f1f77bcf86cd799439012"; CreatedUsers.Add(user); return Task.CompletedTask; }
        public Task<bool> ReplaceIfVersionAsync(User user, int expectedVersion, CancellationToken cancellationToken = default) => Task.FromResult(ReplaceResult);
        public Task<bool> SoftDeleteIfVersionAsync(string id, int expectedVersion, DateTime updatedAt, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<User?> FindByRefreshTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default) => Task.FromResult<User?>(null);
        public Task<bool> RotateRefreshSessionAsync(string userId, string oldTokenHash, RefreshSession replacement, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task RevokeRefreshSessionAsync(string tokenHash, DateTime revokedAt, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RevokeAllRefreshSessionsAsync(string userId, DateTime revokedAt, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
