using backend.Dtos;
using backend.Models;
using backend.Repositories;

namespace backend.Services;

public sealed class ProfileService(IUserRepository repository, IFieldProtector protector, IAuditService audit) : IProfileService
{
    public async Task<VersionedResponse<UserResponse>> GetAsync(CallerContext caller, CancellationToken cancellationToken = default)
    {
        var user = await GetActiveAsync(caller, cancellationToken);
        await audit.RecordAsync(AuditAction.PROFILE_READ, AuditStatus.Success, user.Id, caller.UserId, user.Id, caller.CorrelationId, cancellationToken);
        return Versioned(user);
    }

    public async Task<VersionedResponse<UserResponse>> UpdateAsync(CallerContext caller, string ifMatch, UpdateProfileRequest request, CancellationToken cancellationToken = default)
    {
        var expected = UserService.ParseEtag(ifMatch);
        var user = await GetActiveAsync(caller, cancellationToken);
        UserService.EnsureVersion(user, expected);
        var pan = request.PanNumber.Trim().ToUpperInvariant();
        user.Address = request.Address.Trim();
        user.City = request.City.Trim();
        user.Country = request.Country.Trim().ToUpperInvariant();
        user.Education = request.Education.Trim();
        user.EncryptedAadhaarNumber = protector.Encrypt(request.AadhaarNumber);
        user.AadhaarBlindIndex = protector.BlindIndex(request.AadhaarNumber);
        user.EncryptedPanNumber = protector.Encrypt(pan);
        user.PanBlindIndex = protector.BlindIndex(pan);
        user.UpdatedAt = DateTime.UtcNow;
        user.Version++;
        if (!await repository.ReplaceIfVersionAsync(user, expected, cancellationToken)) throw UserService.Concurrency();
        await audit.RecordAsync(AuditAction.PROFILE_UPDATED, AuditStatus.Success, user.Id, caller.UserId, user.Id, caller.CorrelationId, cancellationToken);
        return Versioned(user);
    }

    public async Task ChangePasswordAsync(CallerContext caller, ChangePasswordRequest request, CancellationToken cancellationToken = default)
    {
        var user = await GetActiveAsync(caller, cancellationToken);
        if (!PasswordSecurity.Verify(request.CurrentPassword, user.PasswordHash)) throw UserService.InvalidCredentials();
        if (!string.Equals(request.NewPassword, request.ConfirmPassword, StringComparison.Ordinal)) throw UserService.Validation("New password confirmation does not match.");
        if (PasswordSecurity.Verify(request.NewPassword, user.PasswordHash)) throw UserService.Conflict("PASSWORD_REUSE", "The new password must differ from the current password.");
        ValidateNewPassword(request.NewPassword, user.Username);
        var expected = user.Version;
        user.PasswordHash = PasswordSecurity.Hash(request.NewPassword);
        user.RefreshSessions.Clear();
        user.UpdatedAt = DateTime.UtcNow;
        user.Version++;
        if (!await repository.ReplaceIfVersionAsync(user, expected, cancellationToken)) throw UserService.Concurrency();
        await audit.RecordAsync(AuditAction.PASSWORD_CHANGED, AuditStatus.Success, user.Id, caller.UserId, user.Id, caller.CorrelationId, cancellationToken);
    }

    private async Task<User> GetActiveAsync(CallerContext caller, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(caller.UserId)) throw new ServiceException(401, "UNAUTHENTICATED", "Unauthorized", "Authentication is required.");
        return await repository.GetByIdAsync(caller.UserId, false, cancellationToken) ?? throw UserService.NotFound();
    }

    private VersionedResponse<UserResponse> Versioned(User user) => new(new UserResponse(user.Id, user.Username, user.Address, user.City, user.Country, protector.MaskAadhaar(protector.Decrypt(user.EncryptedAadhaarNumber)), protector.MaskPan(protector.Decrypt(user.EncryptedPanNumber)), user.Education, user.IsActive, user.CreatedAt, user.UpdatedAt, user.Version), user.ETag);
    private static void ValidateNewPassword(string password, string username)
    {
        var valid = password.Length is >= 12 and <= 128 && password.Any(char.IsLower) && password.Any(char.IsUpper) && password.Any(char.IsDigit) && password.Any(character => !char.IsLetterOrDigit(character));
        if (!valid || password.Contains(username, StringComparison.OrdinalIgnoreCase)) throw UserService.Validation("Password does not meet the required security policy.");
    }
}
