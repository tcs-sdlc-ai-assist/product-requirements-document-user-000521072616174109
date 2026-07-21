using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using backend.Dtos;
using backend.Services;

namespace backend.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/auth")]
public sealed class AuthController(IUserService users) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("login")]
    [ProducesResponseType<TokenResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TokenResponse>> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
        => Ok(await users.LoginAsync(request, CorrelationId(), cancellationToken));

    // Refresh tokens authenticate this endpoint; a Bearer access token may already be expired.
    [AllowAnonymous]
    [HttpPost("refresh")]
    [ProducesResponseType<TokenResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TokenResponse>> Refresh([FromBody] RefreshTokenRequest request, CancellationToken cancellationToken)
        => Ok(await users.RefreshAsync(request, CorrelationId(), cancellationToken));

    // Logout is intentionally idempotent and authenticates using the submitted refresh token.
    [AllowAnonymous]
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest request, CancellationToken cancellationToken)
    {
        await users.LogoutAsync(request, CorrelationId(), cancellationToken);
        return NoContent();
    }

    private string? CorrelationId() => Request.Headers.TryGetValue("X-Correlation-Id", out var value) && value.Count == 1 && !string.IsNullOrWhiteSpace(value[0])
        ? value[0]
        : null;
}
