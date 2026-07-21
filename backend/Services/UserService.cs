using System.Text.RegularExpressions;
using MongoDB.Bson;
using MongoDB.Driver;
using backend.Dtos;
using backend.Models;
using backend.Repositories;

namespace backend.Services;

public sealed class UserService(IUserRepository repository, IFieldProtector protector, ITokenService tokens, IAuditService audit, ILogger<UserService> logger) : IUserService
{
    private static readonly Regex PasswordPolicy = new("^(?=.*[a-z])(?=.*[A-Z])(?=.*\\d)(?=.*[^a-zA-Z0-9]).{12,128}$", RegexOptions.Compiled);
    private static readonly TimeSpan RefreshLifetime = TimeSpan.FromDays(7);

    public async Task<VersionedResponse<UserResponse>> CreateAsync(CallerContext caller, CreateUserRequest request, CancellationToken cancellationToken = default)
    {
        RequireAdmin(caller);
        var username = NormalizeUsername(request.Username);
        ValidatePassword(request.Password, username);
        if (await repository.GetByUsernameAsync(username, cancellationToken) is not null) throw Conflict("USERNAME_NOT_UNIQUE", "Username is already in use.");
        var now = DateTime.UtcNow;
        var user = new User { Username = username, Address = Clean(request.Address), City = Clean(request.City), Country = request.Country.Trim().ToUpperInvariant(), Education = Clean(request.Education), EncryptedAadhaarNumber = protector.Encrypt(request.AadhaarNumber), AadhaarBlindIndex = protector.BlindIndex(request.AadhaarNumber), EncryptedPanNumber = protector.Encrypt(request.PanNumber.Trim().ToUpperInvariant()), PanBlindIndex = protector.BlindIndex(request.PanNumber), PasswordHash = PasswordSecurity.Hash(request.Password), Role = Role.User, IsActive = true, CreatedAt = now, UpdatedAt = now, Version = 1 };
        try { await repository.CreateAsync(user, cancellationToken); }
        catch (MongoWriteException exception) when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey) { throw Conflict("USERNAME_NOT_UNIQUE", "Username is already in use."); }
        catch (MongoException exception)
        {
            logger.LogError(exception, "MongoDB user creation failed.");
            throw DependencyUnavailable();
        }
        await audit.RecordAsync(AuditAction.USER_CREATED, AuditStatus.Success, user.Id, caller.UserId, user.Id, caller.CorrelationId, cancellationToken);
        return Versioned(user);
    }

    public async Task<PagedResult<UserSummaryResponse>> SearchAsync(CallerContext caller, UserSearchQuery query, CancellationToken cancellationToken = default)
    {
        RequireAdmin(caller);
        try
        {
            ValidateSearch(query);
            var (aadhaar, pan) = SearchIndexes(query.Search);
            var page = await repository.SearchAsync(query, aadhaar, pan, cancellationToken);
            await audit.RecordAsync(AuditAction.USER_READ, AuditStatus.Success, caller.UserId, caller.UserId, null, caller.CorrelationId, cancellationToken);
            return new PagedResult<UserSummaryResponse>(page.Items.Select(MapSummary).ToArray(), page.Total, page.Page, page.PageSize, page.TotalPages);
        }
        catch (ArgumentOutOfRangeException exception) { throw Validation(exception.Message); }
        catch (MongoException exception)
        {
            logger.LogError(exception, "MongoDB user search failed.");
            throw DependencyUnavailable();
        }
    }

    public async Task<VersionedResponse<UserResponse>> GetByIdAsync(CallerContext caller, string id, CancellationToken cancellationToken = default)
    {
        RequireAdmin(caller);
        ValidateId(id);
        var user = await repository.GetByIdAsync(id, false, cancellationToken) ?? throw NotFound();
        await audit.RecordAsync(AuditAction.USER_READ, AuditStatus.Success, user.Id, caller.UserId, user.Id, caller.CorrelationId, cancellationToken);
        return Versioned(user);
    }

    public async Task<VersionedResponse<UserResponse>> UpdateAsync(CallerContext caller, string id, string ifMatch, UpdateUserRequest request, CancellationToken cancellationToken = default)
    {
        RequireAdmin(caller);
        var expected = ParseEtag(ifMatch);
        ValidateId(id);
        var user = await repository.GetByIdAsync(id, true, cancellationToken) ?? throw NotFound();
        EnsureVersion(user, expected);
        Apply(user, request.Address, request.City, request.Country, request.AadhaarNumber, request.PanNumber, request.Education);
        user.IsActive = request.IsActive;
        if (!string.IsNullOrWhiteSpace(request.Password)) { ValidatePassword(request.Password, user.Username); user.PasswordHash = PasswordSecurity.Hash(request.Password); user.RefreshSessions.Clear(); }
        user.UpdatedAt = DateTime.UtcNow; user.Version++;
        try
        {
            if (!await repository.ReplaceIfVersionAsync(user, expected, cancellationToken)) throw Concurrency();
        }
        catch (MongoException exception)
        {
            logger.LogError(exception, "MongoDB user update failed for user {UserId}; correlation {CorrelationId}", user.Id, caller.CorrelationId);
            throw DependencyUnavailable();
        }
        await audit.RecordAsync(AuditAction.USER_UPDATED, AuditStatus.Success, user.Id, caller.UserId, user.Id, caller.CorrelationId, cancellationToken);
        return Versioned(user);
    }

    public async Task SoftDeleteAsync(CallerContext caller, string id, string ifMatch, CancellationToken cancellationToken = default)
    {
        RequireAdmin(caller); var expected = ParseEtag(ifMatch); ValidateId(id);
        var user = await repository.GetByIdAsync(id, true, cancellationToken) ?? throw NotFound();
        if (!user.IsActive) return;
        EnsureVersion(user, expected);
        try
        {
            if (!await repository.SoftDeleteIfVersionAsync(id, expected, DateTime.UtcNow, cancellationToken)) throw Concurrency();
        }
        catch (MongoException exception)
        {
            logger.LogError(exception, "MongoDB user soft-delete failed for user {UserId}; correlation {CorrelationId}", id, caller.CorrelationId);
            throw DependencyUnavailable();
        }
        await audit.RecordAsync(AuditAction.USER_SOFT_DELETED, AuditStatus.Success, id, caller.UserId, id, caller.CorrelationId, cancellationToken);
    }

    public async Task<VersionedResponse<UserResponse>> RestoreAsync(CallerContext caller, string id, string ifMatch, CancellationToken cancellationToken = default)
    {
        RequireAdmin(caller); var expected = ParseEtag(ifMatch); ValidateId(id);
        var user = await repository.GetByIdAsync(id, true, cancellationToken) ?? throw NotFound(); EnsureVersion(user, expected);
        user.IsActive = true; user.UpdatedAt = DateTime.UtcNow; user.Version++;
        if (!await repository.ReplaceIfVersionAsync(user, expected, cancellationToken)) throw Concurrency();
        await audit.RecordAsync(AuditAction.USER_UPDATED, AuditStatus.Success, id, caller.UserId, id, caller.CorrelationId, cancellationToken);
        return Versioned(user);
    }

    public async Task<TokenResponse> LoginAsync(LoginRequest request, string? correlationId = null, CancellationToken cancellationToken = default)
    {
        var user = await repository.GetByUsernameAsync(NormalizeUsername(request.Username), cancellationToken);
        if (user is null || !user.IsActive || !PasswordSecurity.Verify(request.Password, user.PasswordHash))
        {
            await audit.RecordAsync(AuditAction.LOGIN, AuditStatus.Failure, user?.Id, user?.Id, user?.Id, correlationId, cancellationToken);
            throw InvalidCredentials();
        }
        var response = await IssueTokenAsync(user, null, cancellationToken);
        await audit.RecordAsync(AuditAction.LOGIN, AuditStatus.Success, user.Id, user.Id, user.Id, correlationId, cancellationToken);
        return response;
    }

    public async Task<TokenResponse> RefreshAsync(RefreshTokenRequest request, string? correlationId = null, CancellationToken cancellationToken = default)
    {
        var hash = tokens.HashRefreshToken(request.RefreshToken);
        var user = await repository.FindByRefreshTokenHashAsync(hash, cancellationToken);
        if (user is null || !user.IsActive) { await audit.RecordAsync(AuditAction.TOKEN_REFRESH, AuditStatus.Failure, user?.Id, user?.Id, user?.Id, correlationId, cancellationToken); throw new ServiceException(401, "INVALID_REFRESH_TOKEN", "Unauthorized", "The refresh token is invalid."); }
        var response = await IssueTokenAsync(user, hash, cancellationToken);
        await audit.RecordAsync(AuditAction.TOKEN_REFRESH, AuditStatus.Success, user.Id, user.Id, user.Id, correlationId, cancellationToken);
        return response;
    }

    public async Task LogoutAsync(LogoutRequest request, string? correlationId = null, CancellationToken cancellationToken = default)
    {
        var hash = tokens.HashRefreshToken(request.RefreshToken);
        var user = await repository.FindByRefreshTokenHashAsync(hash, cancellationToken);
        await repository.RevokeRefreshSessionAsync(hash, DateTime.UtcNow, cancellationToken);
        if (user is not null) await audit.RecordAsync(AuditAction.LOGOUT, AuditStatus.Success, user.Id, user.Id, user.Id, correlationId, cancellationToken);
    }

    private async Task<TokenResponse> IssueTokenAsync(User user, string? oldHash, CancellationToken cancellationToken)
    {
        var refresh = tokens.CreateRefreshToken();
        var session = new RefreshSession { TokenHash = tokens.HashRefreshToken(refresh), CreatedAt = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow.Add(RefreshLifetime) };
        var saved = oldHash is null ? await AddSessionAsync(user, session, cancellationToken) : await repository.RotateRefreshSessionAsync(user.Id, oldHash, session, cancellationToken);
        if (!saved) throw new ServiceException(401, "INVALID_REFRESH_TOKEN", "Unauthorized", "The refresh token is invalid.");
        var access = tokens.CreateAccessToken(user, out var expiresAt);
        return new TokenResponse(access, refresh, "Bearer", expiresAt, new AuthenticatedUserResponse(user.Id, user.Username, user.Role, user.IsActive));
    }

    private async Task<bool> AddSessionAsync(User user, RefreshSession session, CancellationToken cancellationToken) { var version = user.Version; user.RefreshSessions.Add(session); return await repository.ReplaceIfVersionAsync(user, version, cancellationToken); }
    private void Apply(User user, string address, string city, string country, string aadhaar, string pan, string education) { user.Address = Clean(address); user.City = Clean(city); user.Country = country.Trim().ToUpperInvariant(); user.Education = Clean(education); user.EncryptedAadhaarNumber = protector.Encrypt(aadhaar); user.AadhaarBlindIndex = protector.BlindIndex(aadhaar); var normalizedPan = pan.Trim().ToUpperInvariant(); user.EncryptedPanNumber = protector.Encrypt(normalizedPan); user.PanBlindIndex = protector.BlindIndex(normalizedPan); }
    private (string? Aadhaar, string? Pan) SearchIndexes(string? search) => search?.Trim() is { Length: 12 } value && value.All(char.IsDigit) ? (protector.BlindIndex(value), null) : search?.Trim() is { Length: 10 } pan && Regex.IsMatch(pan, "^[A-Za-z]{5}[0-9]{4}[A-Za-z]$") ? (null, protector.BlindIndex(pan)) : (null, null);
    private VersionedResponse<UserResponse> Versioned(User user) => new(Map(user), user.ETag);
    private UserResponse Map(User user) => new(user.Id, user.Username, user.Address, user.City, user.Country, protector.MaskAadhaar(protector.Decrypt(user.EncryptedAadhaarNumber)), protector.MaskPan(protector.Decrypt(user.EncryptedPanNumber)), user.Education, user.IsActive, user.CreatedAt, user.UpdatedAt, user.Version);
    internal static UserSummaryResponse MapSummary(User user) => new(user.Id, user.Username, user.City, user.Country, user.Education, user.IsActive, user.CreatedAt, user.UpdatedAt, user.Version);
    internal static int ParseEtag(string value) { if (string.IsNullOrWhiteSpace(value) || !Regex.IsMatch(value, "^\\\"[1-9][0-9]*\\\"$")) throw new ServiceException(428, "PRECONDITION_REQUIRED", "Precondition required", "A valid If-Match ETag is required."); return int.Parse(value[1..^1]); }
    internal static void EnsureVersion(User user, int expected) { if (user.Version != expected) throw Concurrency(); }
    internal static ServiceException Concurrency() => new(409, "CONCURRENCY_CONFLICT", "Concurrency conflict", "The resource has changed. Reload and try again.");
    internal static ServiceException NotFound() => new(404, "USER_NOT_FOUND", "User not found", "The requested user was not found.");
    internal static ServiceException InvalidCredentials() => new(401, "INVALID_CREDENTIALS", "Unauthorized", "Invalid credentials.");
    internal static ServiceException Conflict(string code, string detail) => new(409, code, "Conflict", detail);
    internal static ServiceException Validation(string detail) => new(422, "VALIDATION_ERROR", "Validation failed", detail);
    private static ServiceException DependencyUnavailable() => new(503, "DEPENDENCY_UNAVAILABLE", "Dependency unavailable", "A required service is temporarily unavailable.");
    private static void RequireAdmin(CallerContext caller) { if (!caller.IsAdmin) throw new ServiceException(403, "FORBIDDEN", "Forbidden", "Administrator access is required."); }
    private static void ValidateId(string id) { if (!ObjectId.TryParse(id, out _)) throw new ServiceException(400, "INVALID_ID", "Malformed request", "The user ID is invalid."); }
    private static void ValidatePassword(string password, string username) { if (!PasswordPolicy.IsMatch(password) || password.Contains(username, StringComparison.OrdinalIgnoreCase) || IsCommon(password)) throw Validation("Password does not meet the required security policy."); }
    private static bool IsCommon(string password) => new[] { "Password123!", "Str0ng!Password-2026", "Welcome123!" }.Contains(password, StringComparer.OrdinalIgnoreCase);
    private static string NormalizeUsername(string username) => username.Trim().ToLowerInvariant();
    private static string Clean(string value) => value.Trim();
    private static void ValidateSearch(UserSearchQuery query) { if (query.Page < 1 || query.PageSize is < 1 or > 100 || !new[] { "username", "city", "country", "education", "createdAt" }.Contains(query.SortBy, StringComparer.OrdinalIgnoreCase) || !new[] { "asc", "desc" }.Contains(query.SortOrder, StringComparer.OrdinalIgnoreCase)) throw Validation("One or more query values are invalid."); }
}
