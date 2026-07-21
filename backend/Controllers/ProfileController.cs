using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Primitives;
using backend.Dtos;
using backend.Models;
using backend.Services;

namespace backend.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/me")]
public sealed class ProfileController(IProfileService profiles) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UserResponse>> Get(CancellationToken cancellationToken)
    {
        var result = await profiles.GetAsync(Caller(), cancellationToken);
        SetEtag(result.ETag);
        return Ok(result.Body);
    }

    [HttpPut]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UserResponse>> Update([FromBody] UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        var result = await profiles.UpdateAsync(Caller(), RequiredIfMatch(), request, cancellationToken);
        SetEtag(result.ETag);
        return Ok(result.Body);
    }

    [HttpPost("password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        await profiles.ChangePasswordAsync(Caller(), request, cancellationToken);
        return NoContent();
    }

    private CallerContext Caller()
    {
        var subject = User.FindFirst("sub")?.Value ?? throw new ServiceException(401, "UNAUTHENTICATED", "Unauthorized", "Authentication is required.");
        var roleValue = User.FindFirst(ClaimTypes.Role)?.Value;
        if (!Enum.TryParse<Role>(roleValue, ignoreCase: false, out var role)) throw new ServiceException(401, "UNAUTHENTICATED", "Unauthorized", "Authentication is required.");
        return new CallerContext(subject, role, CorrelationId());
    }

    private string RequiredIfMatch()
    {
        if (!Request.Headers.TryGetValue("If-Match", out StringValues values) || values.Count != 1 || string.IsNullOrWhiteSpace(values[0]))
        {
            throw new ServiceException(428, "PRECONDITION_REQUIRED", "Precondition required", "A valid If-Match ETag is required.");
        }
        return values[0]!;
    }

    private void SetEtag(string etag) => Response.Headers["ETag"] = etag;

    private string? CorrelationId() => Request.Headers.TryGetValue("X-Correlation-Id", out var value) && value.Count == 1 && !string.IsNullOrWhiteSpace(value[0]) ? value[0] : null;
}