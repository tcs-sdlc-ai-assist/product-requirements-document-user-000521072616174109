using backend.Dtos;
using backend.Models;

namespace backend.Services;

public sealed class ServiceException(int statusCode, string code, string title, string detail) : Exception(detail)
{
    public int StatusCode { get; } = statusCode;
    public string Code { get; } = code;
    public string Title { get; } = title;
}

public sealed record CallerContext(string UserId, Role Role, string? CorrelationId = null)
{
    public bool IsAdmin => Role == Role.Admin;
}

public sealed record VersionedResponse<T>(T Body, string ETag);

public interface IUserService
{
    Task<VersionedResponse<UserResponse>> CreateAsync(CallerContext caller, CreateUserRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<UserSummaryResponse>> SearchAsync(CallerContext caller, UserSearchQuery query, CancellationToken cancellationToken = default);
    Task<VersionedResponse<UserResponse>> GetByIdAsync(CallerContext caller, string id, CancellationToken cancellationToken = default);
    Task<VersionedResponse<UserResponse>> UpdateAsync(CallerContext caller, string id, string ifMatch, UpdateUserRequest request, CancellationToken cancellationToken = default);
    Task SoftDeleteAsync(CallerContext caller, string id, string ifMatch, CancellationToken cancellationToken = default);
    Task<VersionedResponse<UserResponse>> RestoreAsync(CallerContext caller, string id, string ifMatch, CancellationToken cancellationToken = default);
    Task<TokenResponse> LoginAsync(LoginRequest request, string? correlationId = null, CancellationToken cancellationToken = default);
    Task<TokenResponse> RefreshAsync(RefreshTokenRequest request, string? correlationId = null, CancellationToken cancellationToken = default);
    Task LogoutAsync(LogoutRequest request, string? correlationId = null, CancellationToken cancellationToken = default);
}
