using System.ComponentModel.DataAnnotations;
using backend.Models;

namespace backend.Dtos;

public record CreateUserRequest(
    [Required, StringLength(64, MinimumLength = 3), RegularExpression("^[A-Za-z0-9._-]+$")] string Username,
    [Required, StringLength(128, MinimumLength = 12)] string Password,
    [Required, StringLength(250, MinimumLength = 1)] string Address,
    [Required, StringLength(100, MinimumLength = 1)] string City,
    [Required, RegularExpression("^[A-Z]{2}$")] string Country,
    [Required, RegularExpression("^[0-9]{12}$")] string AadhaarNumber,
    [Required, RegularExpression("^[A-Z]{5}[0-9]{4}[A-Z]$")] string PanNumber,
    [Required, StringLength(100, MinimumLength = 1)] string Education);

public record UpdateUserRequest(
    [Required, StringLength(250, MinimumLength = 1)] string Address,
    [Required, StringLength(100, MinimumLength = 1)] string City,
    [Required, RegularExpression("^[A-Z]{2}$")] string Country,
    [Required, RegularExpression("^[0-9]{12}$")] string AadhaarNumber,
    [Required, RegularExpression("^[A-Z]{5}[0-9]{4}[A-Z]$")] string PanNumber,
    [Required, StringLength(100, MinimumLength = 1)] string Education,
    bool IsActive,
    [StringLength(128, MinimumLength = 12)] string? Password);

public record UpdateProfileRequest(
    [Required, StringLength(250, MinimumLength = 1)] string Address,
    [Required, StringLength(100, MinimumLength = 1)] string City,
    [Required, RegularExpression("^[A-Z]{2}$")] string Country,
    [Required, RegularExpression("^[0-9]{12}$")] string AadhaarNumber,
    [Required, RegularExpression("^[A-Z]{5}[0-9]{4}[A-Z]$")] string PanNumber,
    [Required, StringLength(100, MinimumLength = 1)] string Education);

public record ChangePasswordRequest(
    [Required, StringLength(128, MinimumLength = 12)] string CurrentPassword,
    [Required, StringLength(128, MinimumLength = 12)] string NewPassword,
    [Required, StringLength(128, MinimumLength = 12)] string ConfirmPassword);

public record UserResponse(
    string Id,
    string Username,
    string Address,
    string City,
    string Country,
    string AadhaarNumber,
    string PanNumber,
    string Education,
    bool IsActive,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    int Version);

public record UserSummaryResponse(
    string Id,
    string Username,
    string City,
    string Country,
    string Education,
    bool IsActive,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    int Version);

public record UserSearchQuery(
    [Range(1, int.MaxValue)] int Page = 1,
    [Range(1, 100)] int PageSize = 20,
    [StringLength(100, MinimumLength = 1)] string? Search = null,
    [RegularExpression("^[A-Z]{2}$")] string? Country = null,
    [StringLength(100, MinimumLength = 1)] string? Education = null,
    UserStatus Status = UserStatus.active,
    string SortBy = "username",
    string SortOrder = "asc");
