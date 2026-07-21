using System.ComponentModel.DataAnnotations;
using backend.Models;

namespace backend.Dtos;

public record LoginRequest(
    [Required, StringLength(64, MinimumLength = 3), RegularExpression("^[A-Za-z0-9._-]+$")] string Username,
    [Required, StringLength(128, MinimumLength = 12)] string Password);

public record RefreshTokenRequest(
    [Required, StringLength(2048, MinimumLength = 1)] string RefreshToken);

public record LogoutRequest(
    [Required, StringLength(2048, MinimumLength = 1)] string RefreshToken);

public record AuthenticatedUserResponse(
    string Id,
    string Username,
    Role Role,
    bool IsActive);

public record TokenResponse(
    string AccessToken,
    string RefreshToken,
    string TokenType,
    DateTime ExpiresAt,
    AuthenticatedUserResponse User);
