using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Primitives;
using backend.Dtos;
using backend.Models;
using backend.Services;

namespace backend.Controllers;

[ApiController]
[Authorize(Policy = "AdminOnly")]
[Route("api/v1/users")]
public sealed class UsersController(IUserService users) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<UserResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<UserResponse>> Create([FromBody] CreateUserRequest request, CancellationToken cancellationToken)
    {
        var result = await users.CreateAsync(Caller(), request, cancellationToken);
        SetEtag(result.ETag);
        return Created($"/api/v1/users/{result.Body.Id}", result.Body);
    }

    [HttpGet]
    [ProducesResponseType<PagedResult<UserSummaryResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<UserSummaryResponse>>> Search([FromQuery] UserSearchQuery query, CancellationToken cancellationToken)
        => Ok(await users.SearchAsync(Caller(), query, cancellationToken));

    [HttpGet("{id}")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UserResponse>> GetById([FromRoute] string id, CancellationToken cancellationToken)
    {
        var result = await users.GetByIdAsync(Caller(), id, cancellationToken);
        SetEtag(result.ETag);
        return Ok(result.Body);
    }

    [HttpPut("{id}")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UserResponse>> Update([FromRoute] string id, [FromBody] UpdateUserRequest request, CancellationToken cancellationToken)
    {
        var result = await users.UpdateAsync(Caller(), id, RequiredIfMatch(), request, cancellationToken);
        SetEtag(result.ETag);
        return Ok(result.Body);
    }

    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SoftDelete([FromRoute] string id, CancellationToken cancellationToken)
    {
        await users.SoftDeleteAsync(Caller(), id, RequiredIfMatch(), cancellationToken);
        return NoContent();
    }

    private CallerContext Caller() => new(Subject(), Role.Admin, CorrelationId());

    private string Subject() => User.FindFirst("sub")?.Value ?? throw new ServiceException(401, "UNAUTHENTICATED", "Unauthorized", "Authentication is required.");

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