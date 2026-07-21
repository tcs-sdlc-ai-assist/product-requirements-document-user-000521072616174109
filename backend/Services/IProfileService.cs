using backend.Dtos;

namespace backend.Services;

public interface IProfileService
{
    Task<VersionedResponse<UserResponse>> GetAsync(CallerContext caller, CancellationToken cancellationToken = default);
    Task<VersionedResponse<UserResponse>> UpdateAsync(CallerContext caller, string ifMatch, UpdateProfileRequest request, CancellationToken cancellationToken = default);
    Task ChangePasswordAsync(CallerContext caller, ChangePasswordRequest request, CancellationToken cancellationToken = default);
}
